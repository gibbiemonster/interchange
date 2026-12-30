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

using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;

namespace Interchange.Domain.Realtime;

public sealed record ResolvedVehicle(RtVehicle Vehicle, TripInstanceKey? Trip, RealtimeSourceId SourceId)
{
    public string Key => Vehicle.Key;
}

public sealed record SourceHealth(
    RealtimeSourceId SourceId,
    RealtimeFeedKinds Kinds,
    TimeSpan PollInterval,
    DateTimeOffset LastAttemptAt,
    DateTimeOffset? LastSuccessAt,
    DateTimeOffset? HeaderTimestamp,
    int EntityCount,
    string? Error);

public sealed record MatchStats(
    int Matched,
    int Added,
    int Unmatched,
    IReadOnlyDictionary<string, int> UnmatchedByReason,
    IReadOnlyList<string> UnmatchedSamples);

public sealed record RealtimeMeta(
    DateTimeOffset PolledAt,
    IReadOnlyList<SourceHealth> Sources,
    IReadOnlyList<FeedVersionId> Versions,
    MatchStats Matching)
{
    public DateTimeOffset? LatestHeaderTimestamp => Sources.Max(s => s.HeaderTimestamp);

    public RealtimeStatus SourceStatus(RealtimeSourceId sourceId, TimeSpan stalenessThreshold, DateTimeOffset now)
    {
        var source = Sources.FirstOrDefault(s => s.SourceId == sourceId);
        return source is null
            ? RealtimeStatus.Down
            : RealtimeHealth.Evaluate(source.HeaderTimestamp, source.LastSuccessAt, source.PollInterval, stalenessThreshold, now);
    }

    public bool IsUsable(RealtimeSourceId sourceId, TimeSpan stalenessThreshold, DateTimeOffset now) =>
        SourceStatus(sourceId, stalenessThreshold, now) == RealtimeStatus.Ok;

    public bool AlertsVisible(TimeSpan stalenessThreshold, DateTimeOffset now)
    {
        var sources = Sources.Where(s => s.Kinds.HasFlag(RealtimeFeedKinds.Alerts)).ToList();
        if (sources.Count == 0) sources = [.. Sources];
        return sources.Any(s => SourceStatus(s.SourceId, stalenessThreshold, now) != RealtimeStatus.Down);
    }

    public RealtimeStatus Status(TimeSpan stalenessThreshold, DateTimeOffset now) =>
        RealtimeHealth.Combine(
        [
            .. Sources.Select(s => RealtimeHealth.Evaluate(s.HeaderTimestamp, s.LastSuccessAt, s.PollInterval, stalenessThreshold, now)),
        ]);
}

public sealed record ResolvedSnapshot(
    FeedSlug Feed,
    RealtimeMeta Meta,
    IReadOnlyList<ResolvedTrip> Trips,
    IReadOnlyList<ResolvedVehicle> Vehicles,
    IReadOnlyList<RtAlert> Alerts)
{
    public static ResolvedSnapshot Compose(
        FeedSlug feed,
        RealtimeMeta meta,
        IEnumerable<ResolvedTrip> trips,
        IEnumerable<ResolvedVehicle> vehicles,
        IEnumerable<RtAlert> alerts,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(feed);
        ArgumentNullException.ThrowIfNull(meta);

        var vehicleList = vehicles
            .GroupBy(v => v.Key, StringComparer.Ordinal)
            .Select(g => Newest(g, v => v.Vehicle.Timestamp, v => v.SourceId))
            .OrderBy(v => v.Key, StringComparer.Ordinal)
            .ToArray();

        var vehicleByTrip = new Dictionary<TripInstanceKey, ResolvedVehicle>();
        foreach (var vehicle in vehicleList)
            if (vehicle.Trip is { } tripKey) vehicleByTrip.TryAdd(tripKey, vehicle);

        var tripList = trips
            .GroupBy(t => t.Key)
            .Select(g => Newest(g, t => t.Timestamp, t => t.SourceId))
            .Select(t => t.VehicleKey is null && vehicleByTrip.TryGetValue(t.Key, out var v)
                ? t with { VehicleKey = v.Key, VehicleLabel = v.Vehicle.Vehicle?.Label ?? t.VehicleLabel }
                : t)
            .OrderBy(t => t.Key.ToString(), StringComparer.Ordinal)
            .ToArray();

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var alertList = alerts
            .Where(a => seen.Add(a.Id))
            .Where(a => !a.HasEnded(now))
            .OrderBy(a => a.Id, StringComparer.Ordinal)
            .ToArray();

        return new ResolvedSnapshot(feed, meta, tripList, vehicleList, alertList);
    }

    private static T Newest<T>(IEnumerable<T> items, Func<T, DateTimeOffset?> timestamp, Func<T, RealtimeSourceId> source)
    {
        var best = default(T)!;
        var first = true;
        foreach (var item in items)
        {
            if (first)
            {
                best = item;
                first = false;
                continue;
            }
            var (t, bt) = (timestamp(item), timestamp(best));
            var newer = t is not null && (bt is null || t > bt);
            var tie = t == bt && source(item).Value < source(best).Value;
            if (newer || tie) best = item;
        }
        return best;
    }
}
