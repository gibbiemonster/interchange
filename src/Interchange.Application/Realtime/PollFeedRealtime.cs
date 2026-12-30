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
using Interchange.Application.Schedule;
using Interchange.Domain.Quirks;
using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Domain.SharedKernel;

namespace Interchange.Application.Realtime;

public sealed record PollFeedRealtime(FeedSlug Feed, RealtimeLease Lease);

public sealed record PollFeedRealtimeResult(
    long? Generation,
    RealtimeStatus Status,
    int Trips,
    int Vehicles,
    int Alerts,
    MatchStats Matching,
    IReadOnlyList<SourceError> SourceErrors,
    DateTimeOffset? LatestHeaderTimestamp);

public sealed record SourceError(RealtimeSourceId SourceId, string Message)
{
    public override string ToString() => $"{SourceId}: {Message}";
}

public sealed class PollFeedRealtimeHandler(
    IFeedRepository feeds,
    IFeedVersionRepository versions,
    CandidateServiceDays candidateDays,
    IRealtimeFetcher fetcher,
    IEnumerable<IRealtimeAdapter> adapters,
    IEnumerable<FeedQuirks> quirkSets,
    IRealtimePublisher publisher,
    IRealtimePollLog pollLog,
    LastGoodSnapshots lastGood,
    TimeProvider clock,
    ILogger<PollFeedRealtimeHandler> logger)
{
    private const int MaxUnmatchedSamples = 10;

    private const string ResolveFailedReason = "resolve_failed";

    private const double SourceTimeoutShareOfTick = 0.75;

    private static readonly TimeSpan MaxSourceTimeout = TimeSpan.FromSeconds(20);

    private static readonly MatchStats NoStats = new(0, 0, 0, new Dictionary<string, int>(), []);

    public async Task<PollFeedRealtimeResult> HandleAsync(PollFeedRealtime command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        var feed = await feeds.GetBySlugAsync(command.Feed, ct)
            ?? throw new NotFoundException($"Check that feed '{command.Feed}' exists.");
        var sources = feed.RealtimeSources.Where(s => s.Enabled).OrderBy(s => s.Id.Value).ToArray();
        if (!feed.Enabled || sources.Length == 0 || feed.ActiveVersionId is not { } activeVersion) return NothingToPoll(feed, sources.Length);

        var now = clock.GetUtcNow();
        var servedDays = await ServedDaysAsync(feed, activeVersion, now, ct);
        var previous = (await pollLog.GetAsync(feed.Id, ct)).ToDictionary(p => p.SourceId);
        var fetched = await FetchDueSourcesAsync(feed, sources, previous, now, ct);
        var (health, errors) = await RecordPollStatusesAsync(feed, sources, previous, fetched, now, ct);
        var candidates = await candidateDays.LoadAsync(feed.Slug, servedDays, ct);
        var resolution = ResolveSnapshots(CurrentSnapshots(sources, fetched), candidates, now);
        LogResolveFailures(feed, resolution.Failures);

        var versionsUsed = candidates.Select(c => c.Index.VersionId).Distinct().OrderBy(v => v.Value).ToArray();
        var meta = new RealtimeMeta(now, health, versionsUsed, resolution.Stats.Build());
        var resolved = ResolvedSnapshot.Compose(feed.Slug, meta, resolution.Trips, resolution.Vehicles, resolution.Alerts, now);
        var generation = await publisher.PublishGenerationAsync(resolved, command.Lease, ct);

        var status = meta.Status(feed.StalenessThreshold, now);
        LogGeneration(feed, generation, status, resolved, errors);
        return new PollFeedRealtimeResult(
            generation, status, resolved.Trips.Count, resolved.Vehicles.Count, resolved.Alerts.Count, meta.Matching, errors,
            meta.LatestHeaderTimestamp);
    }

    private PollFeedRealtimeResult NothingToPoll(Feed feed, int enabledSources)
    {
        logger.LogDebug("Feed {Feed}: skip polling; enabled {Enabled}, {Sources} enabled sources, active version {Active}",
            feed.Slug, feed.Enabled, enabledSources, feed.ActiveVersionId);
        return new PollFeedRealtimeResult(null, RealtimeStatus.None, 0, 0, 0, NoStats, [], null);
    }

    private async Task<IReadOnlyList<ServiceDayVersion>> ServedDaysAsync(
        Feed feed, FeedVersionId activeVersion, DateTimeOffset now, CancellationToken ct)
    {
        var version = await versions.GetAsync(activeVersion, ct)
            ?? throw new NotFoundException($"Check that active version {activeVersion} of feed '{feed.Slug}' exists.");
        var timezone = version.Metadata?.Timezone;
        if (string.IsNullOrWhiteSpace(timezone))
            logger.LogWarning("Feed {Feed}: match realtime against UTC service days; active version {Version} has no timezone",
                feed.Slug, activeVersion);
        return await candidateDays.VersionsAroundAsync(feed.Id, feed.RefreshPolicy.Mode, activeVersion, timezone, now, ct);
    }

    private async Task<Dictionary<RealtimeSourceId, FetchOutcome>> FetchDueSourcesAsync(
        Feed feed, IReadOnlyList<RealtimeSource> sources, IReadOnlyDictionary<RealtimeSourceId, RealtimePollStatus> previous,
        DateTimeOffset now, CancellationToken ct)
    {
        var tick = RealtimeSourceSchedule.Tick(sources.Select(s => s.PollInterval));
        var due = sources.Where(s => IsDue(s, previous.GetValueOrDefault(s.Id), tick, now));
        var decoder = ResolveDecoder(feed);
        var outcomes = await Task.WhenAll(due.Select(s => FetchAsync(feed, s, decoder, now, SourceTimeout(tick), ct)));
        return outcomes.ToDictionary(o => o.Source.Id);
    }

    /// <summary>After a restart, what a source last sent is gone. Waiting for its turn would publish the feed as empty until then.</summary>
    private bool IsDue(RealtimeSource source, RealtimePollStatus? before, TimeSpan tick, DateTimeOffset now) =>
        (before is { ConsecutiveFailures: 0 } && lastGood.Get(source.Id) is null) ||
        RealtimeSourceSchedule.IsDue(now, before?.LastAttemptAt, source.PollInterval, before?.ConsecutiveFailures ?? 0, tick);

    private static TimeSpan SourceTimeout(TimeSpan tick) => (tick < MaxSourceTimeout ? tick : MaxSourceTimeout) * SourceTimeoutShareOfTick;

    private SourceDecoder ResolveDecoder(Feed feed)
    {
        if (!FeedQuirks.TryResolve(quirkSets, feed.Quirks, out var quirks)) return SourceDecoder.Failed($"Use a known quirk set, got '{feed.Quirks}'");
        var adapter = adapters.FirstOrDefault(a => string.Equals(a.Name, quirks.Decoder, StringComparison.Ordinal));
        return adapter is null ? SourceDecoder.Failed($"Add a decoder named '{quirks.Decoder}'") : new SourceDecoder(adapter, quirks, null);
    }

    private async Task<FetchOutcome> FetchAsync(
        Feed feed, RealtimeSource source, SourceDecoder decoder, DateTimeOffset now, TimeSpan timeout, CancellationToken ct)
    {
        if (decoder.Error is { } error) return FetchOutcome.Failed(source, error);
        using var deadline = new CancellationTokenSource(timeout, clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, deadline.Token);
        try
        {
            var fetchedBody = await fetcher.FetchAsync(feed, source, linked.Token);
            var snapshot = decoder.Quirks.Normalize(decoder.Adapter!.Decode(fetchedBody.Body));
            if (snapshot.Warnings.Count > 0)
                logger.LogDebug("Feed {Feed} source {Source}: review {Count} decode warnings, first: {Warning}",
                    feed.Slug, source.Id, snapshot.Warnings.Count, snapshot.Warnings[0]);
            lastGood.Remember(source.Id, new LastGoodSnapshot(snapshot, now));
            return new FetchOutcome(source, snapshot, null);
        }
        catch (Exception ex) when (ex is RealtimeFetchException or RealtimeDecodeException)
        {
            return FetchOutcome.Failed(source, ex.Message);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            return FetchOutcome.Failed(source, $"Respond within {timeout.TotalSeconds:0.###} s; the source timed out");
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning("Feed {Feed} source {Source}: investigate unexpected {ExceptionType} while polling", feed.Slug, source.Id, ex.GetType().Name);
            return FetchOutcome.Failed(source, $"Investigate unexpected {ex.GetType().Name}");
        }
    }

    private async Task<(List<SourceHealth> Health, List<SourceError> Errors)> RecordPollStatusesAsync(
        Feed feed, IReadOnlyList<RealtimeSource> sources, IReadOnlyDictionary<RealtimeSourceId, RealtimePollStatus> previous,
        IReadOnlyDictionary<RealtimeSourceId, FetchOutcome> fetched, DateTimeOffset now, CancellationToken ct)
    {
        var statuses = new List<RealtimePollStatus>(sources.Count);
        var health = new List<SourceHealth>(sources.Count);
        var errors = new List<SourceError>();
        foreach (var source in sources)
        {
            var before = previous.GetValueOrDefault(source.Id);
            var outcome = fetched.GetValueOrDefault(source.Id);
            var status = outcome is null ? before! : PollStatus(feed.Id, source.Id, before, outcome, now);
            var error = outcome is null ? before!.LastError : outcome.Error;
            if (outcome?.Error is { } failure) errors.Add(new SourceError(source.Id, failure));
            statuses.Add(status);
            health.Add(new SourceHealth(source.Id, source.Kinds, source.PollInterval, status.LastAttemptAt, status.LastSuccessAt,
                status.LastHeaderTimestamp, status.LastEntityCount ?? 0, error));
        }
        await pollLog.RecordAsync(statuses, ct);
        return (health, errors);
    }

    private static RealtimePollStatus PollStatus(
        FeedId feed, RealtimeSourceId source, RealtimePollStatus? before, FetchOutcome outcome, DateTimeOffset now) =>
        outcome.Snapshot is { } snapshot
            ? new RealtimePollStatus(source, feed, now, now, snapshot.HeaderTimestamp, EntityCount(snapshot), 0, null)
            : new RealtimePollStatus(source, feed, now, before?.LastSuccessAt, before?.LastHeaderTimestamp, before?.LastEntityCount,
                (before?.ConsecutiveFailures ?? 0) + 1, outcome.Error);

    private List<SourceSnapshot> CurrentSnapshots(
        IReadOnlyList<RealtimeSource> sources, IReadOnlyDictionary<RealtimeSourceId, FetchOutcome> fetched)
    {
        var snapshots = new List<SourceSnapshot>(sources.Count);
        foreach (var source in sources)
        {
            if ((fetched.GetValueOrDefault(source.Id)?.Snapshot ?? lastGood.Get(source.Id)?.Snapshot) is { } snapshot)
                snapshots.Add(new SourceSnapshot(source.Id, snapshot));
        }
        return snapshots;
    }

    private static Resolution ResolveSnapshots(
        IReadOnlyList<SourceSnapshot> snapshots, IReadOnlyList<CandidateServiceDay> candidates, DateTimeOffset now)
    {
        var resolution = new Resolution();
        foreach (var (source, snapshot) in snapshots)
        {
            foreach (var update in snapshot.TripUpdates) resolution.Add(source, snapshot.HeaderTimestamp, update, candidates, now);
            foreach (var vehicle in snapshot.Vehicles)
                resolution.Vehicles.Add(new ResolvedVehicle(vehicle, MatchedTrip(vehicle.Trip, candidates, now), source));
            resolution.Alerts.AddRange(snapshot.Alerts);
        }
        return resolution;
    }

    private static TripInstanceKey? MatchedTrip(RtTripDescriptor? trip, IReadOnlyList<CandidateServiceDay> candidates, DateTimeOffset now) =>
        trip is not null && TripMatcher.Match(trip, candidates, now) is { Outcome: not TripMatchOutcome.Unmatched } match ? match.Key : null;

    private void LogResolveFailures(Feed feed, IReadOnlyList<ResolveFailure> failures)
    {
        foreach (var failure in failures)
            logger.LogWarning("Feed {Feed} source {Source}: skip trip update {EntityId}; it could not be resolved: {Reason}",
                feed.Slug, failure.Source, failure.EntityId, failure.Reason);
    }

    private void LogGeneration(Feed feed, long generation, RealtimeStatus status, ResolvedSnapshot resolved, IReadOnlyList<SourceError> errors)
    {
        var matching = resolved.Meta.Matching;
        foreach (var error in errors)
            logger.LogWarning("Feed {Feed} realtime source {Source}: {Error}", feed.Slug, error.SourceId, error.Message);
        logger.LogInformation(
            "Feed {Feed} realtime generation {Generation}: report status {Status}, {Trips} trips, {Vehicles} vehicles, {Alerts} alerts; " +
            "record {Matched} matched, {Added} added, {Unmatched} unmatched {UnmatchedByReason}",
            feed.Slug, generation, status, resolved.Trips.Count, resolved.Vehicles.Count, resolved.Alerts.Count,
            matching.Matched, matching.Added, matching.Unmatched,
            string.Join(", ", matching.UnmatchedByReason.Select(r => $"{r.Key}={r.Value}")));
        if (matching.UnmatchedSamples.Count > 0)
            logger.LogInformation("Feed {Feed}: list unmatched samples: {Samples}", feed.Slug, string.Join("; ", matching.UnmatchedSamples));
    }

    private static int EntityCount(RtFeedSnapshot snapshot) => snapshot.TripUpdates.Count + snapshot.Vehicles.Count + snapshot.Alerts.Count;

    private sealed record SourceDecoder(IRealtimeAdapter? Adapter, FeedQuirks Quirks, string? Error)
    {
        public static SourceDecoder Failed(string error) => new(null, FeedQuirks.None, error);
    }

    private sealed record FetchOutcome(RealtimeSource Source, RtFeedSnapshot? Snapshot, string? Error)
    {
        public static FetchOutcome Failed(RealtimeSource source, string error) => new(source, null, error);
    }

    private sealed record SourceSnapshot(RealtimeSourceId Source, RtFeedSnapshot Snapshot);

    private sealed record ResolveFailure(RealtimeSourceId Source, string EntityId, string Reason);

    private sealed class Resolution
    {
        public List<ResolvedTrip> Trips { get; } = [];
        public List<ResolvedVehicle> Vehicles { get; } = [];
        public List<RtAlert> Alerts { get; } = [];
        public List<ResolveFailure> Failures { get; } = [];
        public StatsBuilder Stats { get; } = new();

        public void Add(
            RealtimeSourceId source, DateTimeOffset? header, RtTripUpdate update, IReadOnlyList<CandidateServiceDay> candidates, DateTimeOffset now)
        {
            var match = TripMatcher.Match(update.Trip, candidates, now);
            if (match.Outcome == TripMatchOutcome.Unmatched)
            {
                if (update.Trip.ScheduleRelationship is not (RtTripScheduleRelationship.Added or RtTripScheduleRelationship.New))
                    Stats.Unmatched(match.UnmatchedReason ?? TripMatchReasons.UnknownTrip, update.EntityId);
                return;
            }
            try
            {
                Trips.Add(TripUpdateResolver.Resolve(update, match, source, header));
                Stats.Resolved(match.Outcome);
            }
            catch (DomainException ex)
            {
                Failures.Add(new ResolveFailure(source, update.EntityId, ex.Message));
                Stats.Unmatched(ResolveFailedReason, update.EntityId);
            }
        }
    }

    private sealed class StatsBuilder
    {
        private readonly SortedDictionary<string, int> _byReason = new(StringComparer.Ordinal);
        private readonly List<string> _samples = [];
        private int _matched;
        private int _added;
        private int _unmatched;

        public void Resolved(TripMatchOutcome outcome)
        {
            if (outcome == TripMatchOutcome.Added) _added++;
            else _matched++;
        }

        public void Unmatched(string reason, string entityId)
        {
            _unmatched++;
            _byReason[reason] = _byReason.GetValueOrDefault(reason) + 1;
            if (_samples.Count < MaxUnmatchedSamples) _samples.Add($"{reason}: {entityId}");
        }

        public MatchStats Build() => new(_matched, _added, _unmatched, new Dictionary<string, int>(_byReason, StringComparer.Ordinal), [.. _samples]);
    }
}
