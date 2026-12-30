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
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Timetable;

namespace Interchange.Application.Query;

public sealed record DepartureBoardQuery(GtfsRef Stop, DateTimeOffset From, TimeSpan Window, int Limit, StopVisitKind Kind, BoardPosition? After = null);

public sealed class DepartureBoardHandler(
    FeedDirectory feeds, IScheduleReadModel schedule, IServiceCalendarCache calendars, IRealtimeReader realtime, TimeProvider clock)
{
    internal static readonly TimeSpan Lookback = TimeSpan.FromMinutes(90);

    internal const int RowsPerLimit = 4;

    public async Task<IReadOnlyList<StopVisit>> HandleAsync(DepartureBoardQuery query, CancellationToken ct) =>
        (await HandleManyAsync([query], ct))[0];

    public async Task<IReadOnlyList<IReadOnlyList<StopVisit>>> HandleManyAsync(IReadOnlyList<DepartureBoardQuery> queries, CancellationToken ct)
    {
        var results = new IReadOnlyList<StopVisit>[queries.Count];
        Array.Fill(results, []);
        foreach (var feedGroup in queries.Select((q, i) => (Query: q, Index: i)).GroupBy(x => x.Query.Stop.Feed))
        {
            var context = await feeds.GetAsync(feedGroup.Key, ct);
            if (context is null) continue;
            var boards = await BoardsAsync(context, [.. feedGroup], ct);
            var trips = await RealtimeTripsAsync(context, boards, ct);
            var activations = await feeds.GetActivationsAsync(context, ct);
            foreach (var window in boards.GroupBy(b => (b.Query.From, b.Query.Window, b.Query.Limit)))
                await ScheduleAsync(context, activations, [.. window], trips, ct);
            var now = clock.GetUtcNow();
            foreach (var board in boards) results[board.Index] = Finish(board, trips, now);
        }
        return results;
    }

    private sealed class Board(DepartureBoardQuery query, int index, IReadOnlySet<string> stopIds)
    {
        public DepartureBoardQuery Query { get; } = query;
        public int Index { get; } = index;
        public IReadOnlySet<string> StopIds { get; } = stopIds;
        public List<StopVisit> Scheduled { get; } = [];
    }

    private sealed record ScheduleWindow(
        FeedContext Context, ServiceDayVersion Served, IReadOnlySet<string> ServiceIds, IReadOnlyList<string> StopIds,
        int LookbackSeconds, int FromSeconds, int ToSeconds, int RowsPerBoard);

    private async Task<List<Board>> BoardsAsync(FeedContext context, IReadOnlyList<(DepartureBoardQuery Query, int Index)> queries, CancellationToken ct)
    {
        var refs = queries.Select(q => q.Query.Stop).Distinct().ToList();
        var stops = await schedule.GetStopsAsync(refs, ct);
        var stations = stops.Where(s => s.LocationType == LocationType.Station).Select(s => s.StopId).ToHashSet(StringComparer.Ordinal);
        var children = stations.Count == 0
            ? []
            : await schedule.GetChildStopsAsync([.. stations.Select(id => new GtfsRef(context.Feed.Slug, id))], ct);
        var childrenOf = children.Where(c => c.ParentStation is not null).ToLookup(c => c.ParentStation!, c => c.StopId, StringComparer.Ordinal);

        return
        [
            .. queries.Select(q =>
            {
                var ids = new HashSet<string>(StringComparer.Ordinal) { q.Query.Stop.Id };
                if (stations.Contains(q.Query.Stop.Id)) ids.UnionWith(childrenOf[q.Query.Stop.Id]);
                return new Board(q.Query, q.Index, ids);
            }),
        ];
    }

    private async Task<IReadOnlyList<ResolvedTrip>> RealtimeTripsAsync(FeedContext context, IReadOnlyList<Board> boards, CancellationToken ct)
    {
        var generation = await realtime.GetCurrentAsync(context.Feed.Slug, ct);
        if (generation is null) return [];
        var stopIds = boards.SelectMany(b => b.StopIds).Distinct(StringComparer.Ordinal).ToList();
        var trips = await realtime.GetTripsAtStopsAsync(generation, stopIds, ct);
        var now = clock.GetUtcNow();
        return [.. trips.Where(t => generation.Meta.IsUsable(t.SourceId, context.Feed.StalenessThreshold, now))];
    }

    private async Task ScheduleAsync(
        FeedContext context, IReadOnlyList<VersionActivationRecord> activations, IReadOnlyList<Board> boards,
        IReadOnlyList<ResolvedTrip> realtimeTrips, CancellationToken ct)
    {
        var query = boards[0].Query;
        var lookbackFrom = query.From - Lookback;
        var to = query.From + query.Window;
        var stopIds = boards.SelectMany(b => b.StopIds).Distinct(StringComparer.Ordinal).ToList();
        var feed = context.Feed;
        var days = ServiceDay.InPlay(lookbackFrom, to, context.Zone, ServiceDay.DefaultLatestServiceTime);

        foreach (var served in ServiceDayVersionPolicy.VersionsFor(days, feed.RefreshMode, feed.ActiveVersionId!.Value, activations))
        {
            var serviceIds = await calendars.GetActiveServiceIdsAsync(feed.Slug, served.Version, served.Day.Date, ct);
            if (serviceIds.Count == 0) continue;
            var window = new ScheduleWindow(context, served, serviceIds, stopIds,
                served.Day.SecondsSinceAnchor(lookbackFrom), served.Day.SecondsSinceAnchor(query.From), served.Day.SecondsSinceAnchor(to),
                RowsPerLimit * query.Limit);
            await AddScheduledVisitsAsync(window, boards, LateRuns(realtimeTrips, served.Day), ct);
            await AddFrequencyVisitsAsync(window, boards, ct);
        }
    }

    private static List<string> LateRuns(IReadOnlyList<ResolvedTrip> realtimeTrips, ServiceDay day) =>
        realtimeTrips
            .Where(t => t.Key.ServiceDate == day.Date && t.Key.StartTime is null && t.VersionId is not null)
            .Select(t => t.Key.TripId)
            .Distinct(StringComparer.Ordinal)
            .ToList();

    private async Task AddScheduledVisitsAsync(ScheduleWindow window, IReadOnlyList<Board> boards, IReadOnlyList<string> lateRuns, CancellationToken ct)
    {
        var version = window.Served.Version;
        var rows = await schedule.GetScheduledVisitsAsync(
            new ScheduledVisitQuery(version, window.ServiceIds, window.StopIds, window.FromSeconds, window.ToSeconds,
                window.RowsPerBoard * boards.Count, lateRuns, window.LookbackSeconds), ct);
        var full = boards.Count > 1 && rows.Count(r => VisitSeconds(r) >= window.FromSeconds) >= window.RowsPerBoard * boards.Count;
        foreach (var board in boards)
        {
            var own = rows.Where(r => board.StopIds.Contains(r.StopId)).ToList();
            if (full && own.Count(r => VisitSeconds(r) >= window.FromSeconds) < window.RowsPerBoard)
                own = [.. own.Where(r => VisitSeconds(r) < window.FromSeconds), .. await TopUpAsync(window, board, ct)];
            board.Scheduled.AddRange(own.Select(r => ScheduledVisit(window, r, startTime: null, shiftSeconds: 0)));
        }
    }

    private Task<IReadOnlyList<ScheduledVisitRow>> TopUpAsync(ScheduleWindow window, Board board, CancellationToken ct) =>
        schedule.GetScheduledVisitsAsync(
            new ScheduledVisitQuery(window.Served.Version, window.ServiceIds, [.. board.StopIds], window.FromSeconds, window.ToSeconds,
                window.RowsPerBoard), ct);

    private async Task AddFrequencyVisitsAsync(ScheduleWindow window, IReadOnlyList<Board> boards, CancellationToken ct)
    {
        var templates = await schedule.GetFrequencyVisitsAsync(window.Served.Version, window.ServiceIds, window.StopIds, ct);
        foreach (var template in templates)
        {
            var row = template.Template;
            if ((row.Departure ?? row.Arrival) is not { } time) continue;
            var offset = time.TotalSeconds - row.FirstDeparture.TotalSeconds;
            var runs = FrequencyExpansion.StartsBetween(template.Windows, window.LookbackSeconds - offset, window.ToSeconds - offset);
            foreach (var board in boards.Where(b => b.StopIds.Contains(row.StopId)))
                board.Scheduled.AddRange(runs.Select(start =>
                    ScheduledVisit(window, row, start, start.TotalSeconds - row.FirstDeparture.TotalSeconds)));
        }
    }

    private static int VisitSeconds(ScheduledVisitRow row) => (row.Departure ?? row.Arrival)?.TotalSeconds ?? int.MinValue;

    private static StopVisit ScheduledVisit(ScheduleWindow window, ScheduledVisitRow row, ServiceTime? startTime, int shiftSeconds) =>
        StopVisit.Scheduled(
            window.Context.Feed.Slug,
            new TripInstanceKey(window.Served.Day.Date, row.TripId, startTime),
            window.Served.Version,
            row.RouteId,
            row.DirectionId,
            new ScheduledStopTime(
                row.Headsign, row.StopId, row.StopSequence, row.Arrival, row.Departure, row.PickupType, row.DropOffType,
                row.IsFirstStop, row.IsLastStop),
            window.Served.Day,
            shiftSeconds);

    private static IReadOnlyList<StopVisit> Finish(Board board, IReadOnlyList<ResolvedTrip> trips, DateTimeOffset now)
    {
        var query = board.Query;
        return DepartureBoard.Compose(
            query.Stop.Feed, board.StopIds, board.Scheduled, trips, query.From, query.Window, query.Limit, query.Kind, now, query.After);
    }
}
