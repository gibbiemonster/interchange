// Copyright 2026 gibbiemonster
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using Microsoft.Extensions.Logging;
using Interchange.Application.Registry;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Import;

namespace Interchange.Application.Schedule;

internal sealed record ImportStaticFeed(FeedId FeedId, Stream Archive, ImportSource Source, string? SourceUrl);

internal sealed record ImportStoredStaticFeed(FeedId FeedId, StoredContent Archive, ImportSource Source, string? SourceUrl);

public enum ImportOutcome
{
    Imported,

    Unchanged,

    Failed,
}

public sealed record ImportResult(
    ImportOutcome Outcome,
    FeedVersionId? FeedVersionId,
    IReadOnlyDictionary<string, long> RowCounts,
    int IssueCount,
    string? Error);

public sealed class ImportStaticFeedHandler(
    IFeedRepository feeds,
    IFeedVersionRepository versions,
    IImportIssueRepository issueRepository,
    IContentStore contentStore,
    IGtfsBulkLoader bulkLoader,
    IScheduleStore scheduleStore,
    IGtfsSpecProvider specProvider,
    ImportGateOptions gateOptions,
    ImportRecoveryOptions recoveryOptions,
    TimeProvider clock,
    ILogger<ImportStaticFeedHandler> logger)
{
    private static readonly IReadOnlyDictionary<string, long> NoRows = new Dictionary<string, long>();

    internal async Task<ImportResult> HandleAsync(ImportStaticFeed command, CancellationToken ct)
    {
        var feed = await GetFeedAsync(command.FeedId, ct);
        await using var stored = await contentStore.StoreAsync(command.Archive, ct);
        return await ImportAsync(feed, stored, command.Source, command.SourceUrl, ct);
    }

    internal async Task<ImportResult> HandleAsync(ImportStoredStaticFeed command, CancellationToken ct)
    {
        var feed = await GetFeedAsync(command.FeedId, ct);
        return await ImportAsync(feed, command.Archive, command.Source, command.SourceUrl, ct);
    }

    private async Task<Feed> GetFeedAsync(FeedId feedId, CancellationToken ct) =>
        await feeds.GetAsync(feedId, ct) ?? throw new NotFoundException($"Check that feed {feedId} exists.");

    private async Task<ImportResult> ImportAsync(Feed feed, StoredContent stored, ImportSource source, string? sourceUrl, CancellationToken ct)
    {
        var existing = await versions.FindBySha256Async(feed.Id, stored.Hash, ct);
        if (existing.FirstOrDefault(v => v.IsCurrentContent) is { } same)
        {
            logger.LogInformation("Feed {Feed}: skip archive {Hash}; version {Version} already imported ({Status})",
                feed.Slug, stored.Hash, same.Id, same.Status);
            return new ImportResult(ImportOutcome.Unchanged, same.Id, same.Stats?.RowCounts ?? NoRows, 0, null);
        }

        await ReapAbandonedImportsAsync(feed, ct);

        var version = FeedVersion.Begin(feed.Id, stored.Hash, source, sourceUrl, clock.GetUtcNow());
        await versions.AddAsync(version, ct);
        logger.LogInformation("Feed {Feed}: import archive {Hash} as version {Version}", feed.Slug, stored.Hash, version.Id);

        var issues = new ImportIssueLog();
        VersionStats? stats = null;
        string? failure;
        try
        {
            stats = await LoadAsync(feed, version.Id, stored.Path, issues, ct);
            var metadata = VersionMetadataPolicy.Derive(await scheduleStore.ReadScheduleFactsAsync(version.Id, ct), issues);

            var previous = await CurrentActiveStatsAsync(feed, ct);
            var decision = ImportGatePolicy.Evaluate(stats, previous, gateOptions.With(feed.GateOverrides));
            foreach (var violation in decision.Violations)
                issues.Record(IssueSeverity.Error, violation.Code, violation.Reason, FileOf(violation.Table));

            failure = decision.Passed ? null : "Resolve the import gate violations: " + string.Join(" ", decision.Reasons);
            if (decision.Passed) version.CompleteImport(metadata, stats, clock.GetUtcNow());
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            await FailAsync(feed, version, issues, "Restart the cancelled import.", stats);
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Feed {Feed}: investigate the failed import of version {Version}", feed.Slug, version.Id);
            failure = ex.Message;
        }

        if (failure is not null) return await FailAsync(feed, version, issues, failure, stats);

        await versions.SaveAsync(version, CancellationToken.None);
        await issueRepository.AppendAsync(version.Id, issues, CancellationToken.None);

        logger.LogInformation("Feed {Feed}: mark version {Version} ready; {Rows} rows, {Issues} issue kinds",
            feed.Slug, version.Id, stats!.RowCounts.Values.Sum(), issues.Count);
        return new ImportResult(ImportOutcome.Imported, version.Id, stats.RowCounts, issues.Count, null);
    }

    private async Task<VersionStats> LoadAsync(Feed feed, FeedVersionId versionId, string archivePath, ImportIssueLog issues, CancellationToken ct)
    {
        await scheduleStore.CreatePartitionsAsync(versionId, ct);
        var loaded = await bulkLoader.LoadAsync(versionId, archivePath, specProvider.Spec, issues, ct);

        if (!feed.AgencyFilter.IsEmpty)
        {
            var selection = feed.AgencyFilter.Select(await scheduleStore.ReadAgencyIdsAsync(versionId, ct));
            await scheduleStore.RetainAgenciesAsync(versionId, selection, ct);
        }

        var orphans = await scheduleStore.DeleteOrphansAsync(versionId, ReferenceIntegrityPolicy.Rules, ct);
        var removed = ReferenceIntegrityPolicy.Record(orphans, issues);

        await scheduleStore.AnalyzeAsync(versionId, ct);
        await scheduleStore.BuildShapeLinesAsync(versionId, ct);
        await scheduleStore.BuildStopIndexesAsync(versionId, ct);

        var skipped = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var (file, rows) in issues.SkippedRowsByFile)
        {
            var table = TableOf(file);
            skipped[table] = skipped.GetValueOrDefault(table) + rows;
        }

        var counts = await scheduleStore.ReadCountsAsync(versionId, ct);
        return new VersionStats(counts.RowCounts, counts.TripsWithFewerThanTwoStopTimes, loaded.Values.Sum(), issues.SkippedRows,
            skipped, removed, loaded);
    }

    private async Task ReapAbandonedImportsAsync(Feed feed, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        foreach (var stale in await versions.FindLoadingAsync(feed.Id, ct))
        {
            if (!stale.IsAbandoned(now, recoveryOptions.MaxImportDuration)) continue;
            try
            {
                stale.Abandon(now, recoveryOptions.MaxImportDuration);
                await scheduleStore.DropPartitionsAsync(stale.Id, ct);
                await versions.SaveAsync(stale, ct);
                logger.LogWarning("Feed {Feed}: mark version {Version} failed and drop its partitions; it was abandoned while loading",
                    feed.Slug, stale.Id);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Feed {Feed}: clean up abandoned version {Version}; retry on the next import", feed.Slug, stale.Id);
            }
        }
    }

    private string TableOf(string file) => specProvider.Spec.FindFile(file)?.Table ?? Path.GetFileNameWithoutExtension(file);

    private string? FileOf(string? table) =>
        table is null ? null : specProvider.Spec.Files.FirstOrDefault(f => f.Table == table)?.File ?? table;

    private async Task<VersionStats?> CurrentActiveStatsAsync(Feed feed, CancellationToken ct)
    {
        if (feed.ActiveVersionId is not { } activeId) return null;
        var active = await versions.GetAsync(activeId, ct);
        return active?.Stats;
    }

    private async Task<ImportResult> FailAsync(Feed feed, FeedVersion version, ImportIssueLog issues, string reason, VersionStats? stats)
    {
        version.Fail(reason, clock.GetUtcNow());
        try
        {
            await scheduleStore.DropPartitionsAsync(version.Id, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Feed {Feed}: drop partitions of failed version {Version}", feed.Slug, version.Id);
        }
        await versions.SaveAsync(version, CancellationToken.None);
        try
        {
            await issueRepository.AppendAsync(version.Id, issues, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Feed {Feed}: record issues of failed version {Version}", feed.Slug, version.Id);
        }
        logger.LogWarning("Feed {Feed}: mark version {Version} failed: {Reason}", feed.Slug, version.Id, reason);
        return new ImportResult(ImportOutcome.Failed, version.Id, stats?.RowCounts ?? NoRows, issues.Count, reason);
    }
}
