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

using Interchange.Application.Realtime;
using Interchange.Application.Schedule;
using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Timetable;

namespace Interchange.Application.Query;

public sealed record TripInstanceQuery(FeedSlug Feed, string TripId, DateOnly? ServiceDate, ServiceTime? StartTime);

public sealed record TripInstanceView(
    FeedSlug Feed,
    TripInstanceKey Key,
    FeedVersionId? VersionId,
    TripRow? Trip,
    ResolvedTrip? Realtime,
    IReadOnlyList<StopVisit> Stops);

public sealed class TripInstanceHandler(
    FeedDirectory feeds, IScheduleReadModel schedule, IServiceCalendarCache calendars, IRealtimeReader realtime, TimeProvider clock)
{
    public async Task<TripInstanceView?> HandleAsync(TripInstanceQuery query, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(query.TripId)) return null;
        var context = await feeds.GetAsync(query.Feed, ct);
        if (context is null) return null;
        var now = clock.GetUtcNow();
        var days = query.ServiceDate is { } date ? [ServiceDay.For(date, context.Zone)] : ServiceDay.Around(now, context.Zone);
        var generation = await realtime.GetCurrentAsync(context.Feed.Slug, ct);
        var found = await FindStaticRunsAsync(context, query, days, ct);

        if (generation is not null && query.StartTime is { } start && found.Runs.All(r => r.Start is null)
            && await TryRealtimeFrequencyCopyAsync(context, generation, query.TripId, start, days, found.Trips, now, ct) is { } copy)
            return copy;

        var run = found.Runs
            .OrderBy(r => new TimeWindow(r.SpanStart, r.SpanEnd).DistanceFrom(now))
            .ThenByDescending(r => r.Day.Date)
            .FirstOrDefault();
        if (run is null) return generation is null ? null : await TryRealtimeOnlyAsync(context, generation, query.TripId, days, now, ct);

        var key = new TripInstanceKey(run.Day.Date, query.TripId, run.Start);
        var rt = generation is null ? null : (await UsableAsync(context, generation, [key], now, ct)).FirstOrDefault();
        if (rt?.Relationship == RtTripScheduleRelationship.Deleted) return null;
        return new TripInstanceView(context.Feed.Slug, key, run.Version, run.Trip, rt, ComposeStops(context.Feed.Slug, run, key, rt, now));
    }

    private sealed record StaticRun(ServiceDay Day, FeedVersionId Version, TripRow Trip, IReadOnlyList<TripStopRow> Stops, ServiceTime? Start)
    {
        private int First => Stops.Select(s => s.Departure ?? s.Arrival).FirstOrDefault(t => t is not null)?.TotalSeconds ?? 0;

        public int Shift => Start is { } s ? s.TotalSeconds - First : 0;

        public DateTimeOffset SpanStart => Day.Anchor.AddSeconds(First + Shift);

        public DateTimeOffset SpanEnd =>
            Day.Anchor.AddSeconds((Stops.Select(s => s.Arrival ?? s.Departure).LastOrDefault(t => t is not null)?.TotalSeconds ?? First) + Shift);
    }

    private sealed class StaticRuns
    {
        public Dictionary<FeedVersionId, TripRow?> Trips { get; } = [];
        public Dictionary<FeedVersionId, IReadOnlyList<TripStopRow>> Stops { get; } = [];
        public List<StaticRun> Runs { get; } = [];
    }

    private async Task<StaticRuns> FindStaticRunsAsync(
        FeedContext context, TripInstanceQuery query, IReadOnlyList<ServiceDay> days, CancellationToken ct)
    {
        var feed = context.Feed;
        var activations = await feeds.GetActivationsAsync(context, ct);
        var found = new StaticRuns();
        foreach (var (day, version) in ServiceDayVersionPolicy.VersionsFor(days, feed.RefreshMode, feed.ActiveVersionId!.Value, activations))
        {
            if (!found.Trips.TryGetValue(version, out var trip))
                found.Trips[version] = trip = (await schedule.GetTripsAsync(version, [query.TripId], ct)).FirstOrDefault();
            if (trip is null) continue;
            if (!(await calendars.GetActiveServiceIdsAsync(feed.Slug, version, day.Date, ct)).Contains(trip.ServiceId)) continue;
            if (!TryStartOf(trip, query.StartTime, out var start)) continue;
            if (!found.Stops.TryGetValue(version, out var stops))
                found.Stops[version] = stops = await schedule.GetTripStopsAsync(version, query.TripId, ct);
            if (stops.Count == 0) continue;
            found.Runs.Add(new StaticRun(day, version, trip, stops, start));
        }
        return found;
    }

    private static bool TryStartOf(TripRow trip, ServiceTime? requested, out ServiceTime? start)
    {
        start = null;
        if (trip.Frequencies.Count == 0) return true;
        if (requested is not { } s || !trip.Frequencies.Any(w => w.Contains(s))) return false;
        start = s;
        return true;
    }

    private async Task<TripInstanceView?> TryRealtimeFrequencyCopyAsync(
        FeedContext context, RealtimeGeneration generation, string tripId, ServiceTime start, IReadOnlyList<ServiceDay> days,
        IReadOnlyDictionary<FeedVersionId, TripRow?> trips, DateTimeOffset now, CancellationToken ct)
    {
        var keys = days.Select(d => new TripInstanceKey(d.Date, tripId, start)).ToList();
        var copy = Nearest(await UsableAsync(context, generation, keys, now, ct), now);
        if (copy is null) return null;
        var template = copy.VersionId is { } v && trips.TryGetValue(v, out var t) ? t : null;
        return RealtimeOnly(context.Feed.Slug, copy, template, now);
    }

    private async Task<TripInstanceView?> TryRealtimeOnlyAsync(
        FeedContext context, RealtimeGeneration generation, string tripId, IReadOnlyList<ServiceDay> days, DateTimeOffset now, CancellationToken ct)
    {
        var keys = days.Select(d => new TripInstanceKey(d.Date, tripId)).ToList();
        var added = Nearest(await UsableAsync(context, generation, keys, now, ct), now);
        return added is null ? null : RealtimeOnly(context.Feed.Slug, added, null, now);
    }

    private static List<StopVisit> ComposeStops(FeedSlug feed, StaticRun run, TripInstanceKey key, ResolvedTrip? rt, DateTimeOffset now)
    {
        var visits = new List<StopVisit>(run.Stops.Count);
        for (var i = 0; i < run.Stops.Count; i++)
        {
            var row = run.Stops[i];
            var visit = StopVisit.Scheduled(
                feed, key, run.Version, run.Trip.RouteId, run.Trip.DirectionId,
                new ScheduledStopTime(
                    row.StopHeadsign ?? run.Trip.Headsign, row.StopId, row.StopSequence, row.Arrival, row.Departure,
                    row.PickupType, row.DropOffType, IsFirstStop: i == 0, IsLastStop: i == run.Stops.Count - 1),
                run.Day,
                run.Shift);
            visits.Add(rt?.StopAt(row.StopSequence, row.StopId) is { } stop ? StopVisits.Merge(visit, rt, stop, now) : visit);
        }
        return visits;
    }

    private async Task<IReadOnlyList<ResolvedTrip>> UsableAsync(
        FeedContext context, RealtimeGeneration generation, IReadOnlyCollection<TripInstanceKey> keys, DateTimeOffset now, CancellationToken ct)
    {
        var trips = await realtime.GetTripsAsync(generation, keys, ct);
        return [.. trips.Where(t => generation.Meta.IsUsable(t.SourceId, context.Feed.StalenessThreshold, now))];
    }

    private static ResolvedTrip? Nearest(IReadOnlyList<ResolvedTrip> trips, DateTimeOffset now) =>
        trips
            .Where(t => t.Relationship != RtTripScheduleRelationship.Deleted)
            .OrderBy(t =>
            {
                var times = t.Stops.SelectMany(s => new[] { s.Arrival.Effective, s.Departure.Effective }).OfType<DateTimeOffset>().ToList();
                return times.Count == 0 ? TimeSpan.MaxValue : new TimeWindow(times.Min(), times.Max()).DistanceFrom(now);
            })
            .ThenByDescending(t => t.Key.ServiceDate)
            .FirstOrDefault();

    private static TripInstanceView RealtimeOnly(FeedSlug feed, ResolvedTrip trip, TripRow? template, DateTimeOffset now) =>
        new(feed, trip.Key, trip.VersionId, template, trip, [.. trip.Stops.Select((_, i) => StopVisits.FromTrip(feed, trip, i, now))]);
}
