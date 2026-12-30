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

using Interchange.Domain.Realtime;
using Interchange.Domain.Schedule.Maps;

namespace Interchange.Application.Query;

public sealed record TripPlanQuery(TripEnd From, TripEnd To, DateTimeOffset? Time, bool ArriveBy, int Limit, int ChangeMinutes);

public sealed record PlannedOption(IReadOnlyList<PlannedLeg> Legs)
{
    public DateTimeOffset Departs => Legs[0].Departs;
    public DateTimeOffset Arrives => Legs[^1].Arrives;

    private int Rides => Legs.Count(l => !l.IsWalk && !l.StaysSeated);

    /// <summary>Whether another leaves no earlier and arrives no later. Fewer changes can make up for that, but only so much.</summary>
    internal bool IsWorseThan(PlannedOption other) =>
        !ReferenceEquals(this, other)
        && other.Departs >= Departs && other.Arrives <= Arrives
        && (other.Departs > Departs || other.Arrives < Arrives || other.Rides < Rides)
        && (other.Rides <= Rides || Arrives - Departs > other.Arrives - other.Departs + WorthAChange);

    private static readonly TimeSpan WorthAChange = TimeSpan.FromMinutes(10);
}

/// <summary>A ride has where to board and alight; a walk has neither. Times are live where they're known.</summary>
public sealed record PlannedLeg(
    RoutedStop From, RoutedStop To, DateTimeOffset Departs, DateTimeOffset Arrives, StopVisit? Board, StopVisit? Alight, bool StaysSeated)
{
    public bool IsWalk => Board is null;
}

public sealed class PlanTripHandler(ITripRouter router, TripInstanceHandler trips, TimeProvider clock)
{
    public const int MaxLimit = 8;

    /// <summary>Some options won't survive live times, so a few more are asked for than are shown.</summary>
    private const int Spare = 4;

    /// <summary>Streets are longer than straight lines by about a third, and riders slower than the router's 1.5 m/s.</summary>
    private const double StreetFactor = 1.5;

    /// <summary>Leaving this much late still counts as leaving now.</summary>
    private static readonly TimeSpan Grace = TimeSpan.FromMinutes(1);

    public async Task<IReadOnlyList<PlannedOption>> HandleAsync(TripPlanQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var now = clock.GetUtcNow();
        var time = query.Time?.ToUniversalTime() ?? now;
        var routed = await router.FindAsync(
            new RouteSearch(query.From, query.To, time, query.ArriveBy, query.Limit + Spare, query.ChangeMinutes), ct);

        var runs = await LoadRunsAsync([.. routed.SelectMany(o => o.Legs).Select(l => l.Trip).OfType<RoutedTrip>().Distinct()], ct);
        var earliest = query.ArriveBy ? now : (time > now ? time : now);
        var able = routed
            .Select(o => Live(o, runs))
            .OfType<PlannedOption>()
            .Where(o => o.Departs >= earliest - Grace && (!query.ArriveBy || o.Arrives <= time + Grace))
            .DistinctBy(o => string.Join('|', o.Legs.Where(l => !l.IsWalk).Select(l => $"{l.Board!.Feed}:{l.Board.Trip}")), StringComparer.Ordinal)
            .ToArray();
        var options = able.Where(o => !able.Any(o.IsWorseThan));
        // The latest ways to arrive in time are the useful ones, but they're still read earliest first.
        return query.ArriveBy
            ? [.. options.OrderByDescending(o => o.Departs).Take(query.Limit).OrderBy(o => o.Departs)]
            : [.. options.OrderBy(o => o.Arrives).ThenByDescending(o => o.Departs).Take(query.Limit).OrderBy(o => o.Departs).ThenBy(o => o.Arrives)];
    }

    private async Task<IReadOnlyDictionary<RoutedTrip, TripInstanceView>> LoadRunsAsync(IReadOnlyList<RoutedTrip> wanted, CancellationToken ct)
    {
        var found = new Dictionary<RoutedTrip, TripInstanceView>();
        foreach (var batch in wanted.Chunk(4))
        {
            var views = await Task.WhenAll(batch.Select(async trip => (trip, View: await LoadAsync(trip, ct))));
            foreach (var (trip, view) in views) if (view is not null) found[trip] = view;
        }
        return found;
    }

    private async Task<TripInstanceView?> LoadAsync(RoutedTrip trip, CancellationToken ct) =>
        await trips.HandleAsync(new TripInstanceQuery(trip.Feed, trip.TripId, trip.ServiceDate, null), ct)
        ?? (trip.StartTime is { } start ? await trips.HandleAsync(new TripInstanceQuery(trip.Feed, trip.TripId, trip.ServiceDate, start), ct) : null);

    /// <summary>The option at its live times. Null if a run is canceled, skips a stop, or a change can't be made any more.</summary>
    private PlannedOption? Live(RoutedOption option, IReadOnlyDictionary<RoutedTrip, TripInstanceView> runs)
    {
        var legs = new List<PlannedLeg>(option.Legs.Count);
        foreach (var leg in option.Legs)
        {
            if (leg.Trip is not { } trip)
            {
                legs.Add(new PlannedLeg(leg.From, leg.To, leg.Departs, leg.Arrives, null, null, false));
                continue;
            }
            if (!runs.TryGetValue(trip, out var run) || Calls(run, leg) is not var (board, alight)) return null;
            if (!Runs(board.Departure) || !Runs(alight.Arrival)) return null;
            legs.Add(new PlannedLeg(leg.From, leg.To, board.Departure.Effective ?? leg.Departs, alight.Arrival.Effective ?? leg.Arrives, board, alight, leg.StaysSeated));
        }
        if (legs.All(l => l.IsWalk)) return null;
        return FitWalks(legs) ? new PlannedOption(legs) : null;
    }

    private static bool Runs(StopTimeEstimate time) => time.Status is not (StopTimeStatus.Canceled or StopTimeStatus.Skipped);

    /// <summary>A run can call at a stop twice, so the times decide which.</summary>
    private static (StopVisit Board, StopVisit Alight)? Calls(TripInstanceView run, RoutedLeg leg)
    {
        var board = run.Stops.Where(s => s.StopId == leg.From.StopId).MinBy(s => Apart(s.Departure.Scheduled ?? s.Departure.Effective, leg.Departs));
        if (board is null) return null;
        var alight = run.Stops.SkipWhile(s => !ReferenceEquals(s, board)).Skip(1)
            .Where(s => s.StopId == leg.To.StopId).MinBy(s => Apart(s.Arrival.Scheduled ?? s.Arrival.Effective, leg.Arrives));
        return alight is null ? null : (board, alight);
    }

    private static TimeSpan Apart(DateTimeOffset? time, DateTimeOffset expected) => time is { } t ? (t - expected).Duration() : TimeSpan.MaxValue;

    /// <summary>Moves walks to meet the rides at their live times. False when one no longer fits between them.</summary>
    private bool FitWalks(List<PlannedLeg> legs)
    {
        for (var i = 0; i < legs.Count; i++)
        {
            var leg = legs[i];
            if (!leg.IsWalk)
            {
                if (i > 0 && !legs[i - 1].IsWalk && legs[i - 1].Arrives > leg.Departs) return false;
                continue;
            }
            var (isFirst, isLast) = (i == 0, i == legs.Count - 1);
            var length = leg.Arrives - leg.Departs;
            // Walks at either end are the router's guess. Those between stops are the agency's own, or a short hop.
            if ((isFirst || isLast) && !router.WalksFollowStreets) length = TimeSpan.FromMinutes(Math.Ceiling(length.TotalMinutes * StreetFactor));
            var departs = isFirst ? legs[i + 1].Departs - length : legs[i - 1].Arrives;
            legs[i] = leg with { Departs = departs, Arrives = departs + length };
            if (!isFirst && !isLast && departs + length > legs[i + 1].Departs) return false;
        }
        return true;
    }

    /// <summary>How long walking the whole way takes, by the same reckoning.</summary>
    public static TimeSpan Walk(MapPoint from, MapPoint to)
    {
        const double metersPerDegree = 111_320, straightMetersPerSecond = 1.0;
        var north = (to.Lat - from.Lat) * metersPerDegree;
        var east = (to.Lon - from.Lon) * metersPerDegree * Math.Cos(from.Lat * Math.PI / 180);
        return TimeSpan.FromMinutes(Math.Ceiling(Math.Sqrt(north * north + east * east) / straightMetersPerSecond / 60));
    }
}
