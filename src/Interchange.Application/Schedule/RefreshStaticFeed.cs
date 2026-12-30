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

namespace Interchange.Application.Schedule;

public sealed record RefreshStaticFeed(FeedId FeedId, bool Force = false)
{
    public static RefreshStaticFeed Forced(FeedId feedId) => new(feedId, Force: true);
}

public enum StaticRefreshOutcome
{
    Imported,

    Unchanged,

    NotModified,

    FetchFailed,

    ImportFailed,

    Busy,

    NotDue,

    NoSource,
}

public sealed record StaticRefreshResult(
    StaticRefreshOutcome Outcome,
    FeedVersionId? VersionId,
    bool Activated,
    IReadOnlyList<FeedVersionId> Dropped,
    string? Error,
    StaticFetchState? State);

public sealed class RefreshStaticFeedHandler(
    IFeedImportLock locks,
    IFeedRepository feeds,
    IFeedVersionRepository versions,
    IStaticFetchStateStore states,
    IStaticFeedFetcher fetcher,
    ImportStaticFeedHandler importer,
    ActivateWithRetentionHandler activator,
    TimeProvider clock,
    ILogger<RefreshStaticFeedHandler> logger)
{
    private static readonly IReadOnlyList<FeedVersionId> NoneDropped = [];

    public async Task<StaticRefreshResult> HandleAsync(RefreshStaticFeed command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        await using var held = await locks.TryAcquireAsync(command.FeedId, ct);
        if (held is null)
        {
            logger.LogInformation("Feed {FeedId}: skip static refresh; another process holds the import lock", command.FeedId);
            return Skipped(StaticRefreshOutcome.Busy);
        }

        var feed = await feeds.GetAsync(command.FeedId, ct)
            ?? throw new NotFoundException($"Check that feed {command.FeedId} exists.");
        if (feed.StaticSource is not { } source)
        {
            logger.LogWarning("Feed {Feed}: skip static refresh; set a static source URL on the feed", feed.Slug);
            return Skipped(StaticRefreshOutcome.NoSource);
        }

        var previous = await states.GetAsync(feed.Id, ct);
        if (!command.Force && (!feed.Enabled || !StaticRefreshSchedule.IsDue(feed.Id, feed.RefreshPolicy, previous, clock.GetUtcNow())))
            return Skipped(StaticRefreshOutcome.NotDue);

        StaticFetchResponse response;
        try
        {
            response = await FetchAsync(feed, previous, command.Force, ct);
        }
        catch (StaticFetchException ex)
        {
            return await FailAsync(feed, previous, StaticFetchOutcome.FetchFailed, ex.Message, version: null);
        }

        await using (response)
        {
            return response.IsNotModified
                ? await RecordNotModifiedAsync(feed, previous, response)
                : await ImportAsync(feed, source, previous, response, ct);
        }
    }

    private Task<StaticFetchResponse> FetchAsync(Feed feed, StaticFetchState? previous, bool force, CancellationToken ct) =>
        force
            ? fetcher.FetchAsync(feed, null, null, ct)
            : fetcher.FetchAsync(feed, previous?.ETag, previous?.LastModified, ct);

    private async Task<StaticRefreshResult> RecordNotModifiedAsync(Feed feed, StaticFetchState? previous, StaticFetchResponse response)
    {
        var state = StaticFetchState.Succeeded(feed.Id, previous, StaticFetchOutcome.NotModified, response.ETag, response.LastModified, clock.GetUtcNow());
        await states.RecordAsync(state, CancellationToken.None);
        logger.LogDebug("Feed {Feed}: skip import; the static source is unmodified", feed.Slug);
        return new StaticRefreshResult(StaticRefreshOutcome.NotModified, null, false, NoneDropped, null, state);
    }

    private async Task<StaticRefreshResult> ImportAsync(
        Feed feed, StaticSource source, StaticFetchState? previous, StaticFetchResponse response, CancellationToken ct)
    {
        ImportResult import;
        try
        {
            import = await importer.HandleAsync(new ImportStaticFeed(feed.Id, response.Body, ImportSource.Url, source.Url.ToString()), ct);
        }
        catch (StaticFetchException ex)
        {
            return await FailAsync(feed, previous, StaticFetchOutcome.FetchFailed, ex.Message, version: null);
        }

        if (import.Outcome == ImportOutcome.Failed)
            return await FailAsync(feed, previous, StaticFetchOutcome.ImportFailed, import.Error ?? "Investigate the failed import", import.FeedVersionId);

        var versionId = import.FeedVersionId ?? throw new InvalidOperationException($"Return a version from the import of feed '{feed.Slug}'; it returned {import.Outcome}.");
        var version = await versions.GetAsync(versionId, ct)
            ?? throw new InvalidOperationException($"Check that feed version {versionId} of feed '{feed.Slug}' exists after its import.");
        var outcome = import.Outcome == ImportOutcome.Imported ? StaticFetchOutcome.Imported : StaticFetchOutcome.Unchanged;
        return AutoActivationPolicy.ShouldActivate(feed.RefreshPolicy, version, feed.ActiveVersionId)
            ? await ActivateAsync(feed, previous, response, outcome, versionId, ct)
            : await RecordSuccessAsync(feed, previous, response, outcome, versionId, activated: false, NoneDropped);
    }

    private async Task<StaticRefreshResult> ActivateAsync(
        Feed feed, StaticFetchState? previous, StaticFetchResponse response, StaticFetchOutcome outcome, FeedVersionId versionId,
        CancellationToken ct)
    {
        IReadOnlyList<FeedVersionId> dropped;
        try
        {
            (_, dropped) = await activator.HandleAsync(new ActivateFeedVersion(feed.Id, versionId), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Feed {Feed}: check the activation of imported version {Version}", feed.Slug, versionId);
            return await FailAsync(feed, previous, StaticFetchOutcome.ImportFailed,
                $"Check the activation of version {versionId}; it failed with {ex.GetType().Name}.", versionId);
        }
        return await RecordSuccessAsync(feed, previous, response, outcome, versionId, activated: true, dropped);
    }

    private async Task<StaticRefreshResult> RecordSuccessAsync(
        Feed feed, StaticFetchState? previous, StaticFetchResponse response, StaticFetchOutcome outcome, FeedVersionId versionId,
        bool activated, IReadOnlyList<FeedVersionId> dropped)
    {
        var recorded = StaticFetchState.Succeeded(feed.Id, previous, outcome, response.ETag, response.LastModified, clock.GetUtcNow());
        await states.RecordAsync(recorded, CancellationToken.None);
        logger.LogInformation("Feed {Feed}: record static refresh {Outcome} for version {Version}{Activated}{Dropped}",
            feed.Slug, outcome, versionId, activated ? ", activate" : "",
            dropped.Count > 0 ? ", drop " + string.Join(", ", dropped) : "");
        return new StaticRefreshResult(
            outcome == StaticFetchOutcome.Imported ? StaticRefreshOutcome.Imported : StaticRefreshOutcome.Unchanged,
            versionId, activated, dropped, null, recorded);
    }

    private async Task<StaticRefreshResult> FailAsync(
        Feed feed, StaticFetchState? previous, StaticFetchOutcome outcome, string error, FeedVersionId? version)
    {
        var state = StaticFetchState.Failed(feed.Id, previous, outcome, error, clock.GetUtcNow());
        await states.RecordAsync(state, CancellationToken.None);
        logger.LogWarning("Feed {Feed}: record static refresh {Outcome} ({Failures} in a row): {Error}",
            feed.Slug, outcome, state.ConsecutiveFailures, error);
        return new StaticRefreshResult(
            outcome == StaticFetchOutcome.FetchFailed ? StaticRefreshOutcome.FetchFailed : StaticRefreshOutcome.ImportFailed,
            version, false, NoneDropped, error, state);
    }

    private static StaticRefreshResult Skipped(StaticRefreshOutcome outcome) => new(outcome, null, false, NoneDropped, null, null);
}
