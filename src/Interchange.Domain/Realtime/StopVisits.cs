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
using Interchange.Domain.Schedule.Timetable;
using Interchange.Domain.SharedKernel;

namespace Interchange.Domain.Realtime;

public enum StopVisitKind
{
    Departures,
    Arrivals,
}

public sealed record StopVisit(
    FeedSlug Feed,
    TripInstanceKey Trip,
    FeedVersionId? VersionId,
    string? RouteId,
    int? DirectionId,
    string? Headsign,
    string StopId,
    int? StopSequence,
    StopTimeEstimate Arrival,
    StopTimeEstimate Departure,
    int? RealtimeAgeSeconds,
    BoardingRule PickupType,
    BoardingRule DropOffType,
    bool IsFirstStop,
    bool IsLastStop,
    RtTripScheduleRelationship? Relationship,
    string? VehicleKey,
    IReadOnlyDictionary<string, string> Extensions)
{
    internal StopTimeEstimate Primary(StopVisitKind kind) => kind == StopVisitKind.Departures ? Departure : Arrival;

    public static StopVisit Scheduled(
        FeedSlug feed, TripInstanceKey trip, FeedVersionId version, string? routeId, int? directionId,
        ScheduledStopTime stop, ServiceDay day, int shiftSeconds)
    {
        ArgumentNullException.ThrowIfNull(stop);
        var arrival = day.At(stop.Arrival, shiftSeconds);
        var departure = day.At(stop.Departure, shiftSeconds);
        return new StopVisit(
            feed,
            trip,
            version,
            routeId,
            directionId,
            stop.Headsign,
            stop.StopId,
            stop.StopSequence,
            StopTimeEstimate.FromSchedule(arrival ?? departure),
            StopTimeEstimate.FromSchedule(departure ?? arrival),
            RealtimeAgeSeconds: null,
            stop.PickupType,
            stop.DropOffType,
            stop.IsFirstStop,
            stop.IsLastStop,
            Relationship: null,
            VehicleKey: null,
            RtExtensions.None);
    }
}

public sealed record ScheduledStopTime(
    string? Headsign,
    string StopId,
    int StopSequence,
    ServiceTime? Arrival,
    ServiceTime? Departure,
    BoardingRule PickupType,
    BoardingRule DropOffType,
    bool IsFirstStop,
    bool IsLastStop);

public static class StopVisits
{
    public static StopVisit Merge(StopVisit scheduled, ResolvedTrip trip, ResolvedStopTime stop, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(scheduled);
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(stop);
        return scheduled with
        {
            Arrival = stop.Arrival,
            Departure = stop.Departure,
            RealtimeAgeSeconds = AgeSeconds(trip, stop, now),
            Relationship = trip.Relationship,
            VehicleKey = trip.VehicleKey,
            Extensions = Extensions(trip, stop),
        };
    }

    public static StopVisit FromTrip(FeedSlug feed, ResolvedTrip trip, int index, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(trip);
        var stop = trip.Stops[index];
        return new StopVisit(
            feed,
            trip.Key,
            trip.VersionId,
            trip.RouteId,
            trip.DirectionId,
            Headsign: null,
            stop.StopId,
            stop.StopSequence,
            stop.Arrival,
            stop.Departure,
            AgeSeconds(trip, stop, now),
            stop.PickupType,
            stop.DropOffType,
            IsFirstStop: index == 0,
            IsLastStop: index == trip.Stops.Count - 1,
            trip.Relationship,
            trip.VehicleKey,
            Extensions(trip, stop));
    }

    internal static int? AgeSeconds(ResolvedTrip trip, ResolvedStopTime stop, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(stop);
        if (stop.Arrival.Source == TimeSource.Schedule && stop.Departure.Source == TimeSource.Schedule) return null;
        if (trip.Timestamp is not { } timestamp) return null;
        return (int)Math.Max(0, Math.Floor((now - timestamp).TotalSeconds));
    }

    private static IReadOnlyDictionary<string, string> Extensions(ResolvedTrip trip, ResolvedStopTime stop)
    {
        if (trip.Extensions.Count == 0) return stop.Extensions;
        if (stop.Extensions.Count == 0) return trip.Extensions;
        var merged = new Dictionary<string, string>(trip.Extensions, StringComparer.Ordinal);
        foreach (var (key, value) in stop.Extensions) merged[key] = value;
        return merged;
    }
}

public static class DepartureBoard
{
    public static IReadOnlyList<StopVisit> Compose(
        FeedSlug feed,
        IReadOnlySet<string> stopIds,
        IReadOnlyList<StopVisit> scheduled,
        IReadOnlyList<ResolvedTrip> trips,
        DateTimeOffset from,
        TimeSpan window,
        int limit,
        StopVisitKind kind,
        DateTimeOffset now,
        BoardPosition? after = null)
    {
        ArgumentNullException.ThrowIfNull(stopIds);
        ArgumentNullException.ThrowIfNull(scheduled);
        ArgumentNullException.ThrowIfNull(trips);
        if (limit < 1) throw new DomainException($"Set the board limit to at least 1, got {limit}.");

        var byKey = trips.ToDictionary(t => t.Key);
        var visits = new List<StopVisit>(scheduled.Count);
        var covered = new HashSet<(TripInstanceKey, int)>();
        foreach (var visit in scheduled)
        {
            if (!byKey.TryGetValue(visit.Trip, out var trip))
            {
                visits.Add(visit);
                continue;
            }
            if (visit.StopSequence is { } sequence) covered.Add((visit.Trip, sequence));
            if (trip.Relationship == RtTripScheduleRelationship.Deleted) continue;
            visits.Add(trip.StopAt(visit.StopSequence, visit.StopId) is { } stop ? StopVisits.Merge(visit, trip, stop, now) : visit);
        }

        foreach (var trip in trips)
        {
            if (trip.Relationship == RtTripScheduleRelationship.Deleted) continue;
            for (var i = 0; i < trip.Stops.Count; i++)
            {
                var stop = trip.Stops[i];
                var stopId = stopIds.Contains(stop.StopId) ? stop.StopId
                    : stop.AssignedStopId is { } assigned && stopIds.Contains(assigned) ? assigned
                    : null;
                if (stopId is null) continue;
                if (stop.StopSequence is { } sequence && covered.Contains((trip.Key, sequence))) continue;
                if (stop.StopSequence is null && scheduled.Any(v => v.Trip == trip.Key && v.StopId == stopId)) continue;
                visits.Add(StopVisits.FromTrip(feed, trip, i, now) with { StopId = stopId });
            }
        }

        var to = from + window;
        return
        [
            .. visits
                .Where(v => kind == StopVisitKind.Departures
                    ? !v.IsLastStop && v.PickupType != BoardingRule.None
                    : !v.IsFirstStop && v.DropOffType != BoardingRule.None)
                .Select(v => (Visit: v, Position: BoardPosition.Of(v, kind)))
                .Where(p => p.Position is { } position && position.Time >= from && position.Time <= to && (after is null || position > after.Value))
                .OrderBy(p => p.Position)
                .Select(p => p.Visit)
                .Take(limit),
        ];
    }
}

public static class VehicleProgress
{
    public static IReadOnlyList<ResolvedStopTime> NextStops(RtVehicle vehicle, ResolvedTrip? trip, DateTimeOffset now, int limit)
    {
        ArgumentNullException.ThrowIfNull(vehicle);
        if (limit < 1) throw new DomainException($"Set the next stops limit to at least 1, got {limit}.");
        if (trip is null) return [];
        var stops = trip.Stops;
        int? index = null;
        if (vehicle.CurrentStopSequence is { } sequence)
            for (var i = 0; i < stops.Count && index is null; i++)
                if (stops[i].StopSequence == sequence) index = i;
        if (index is null && vehicle.StopId is { } stopId)
            for (var i = 0; i < stops.Count && index is null; i++)
                if (string.Equals(stops[i].StopId, stopId, StringComparison.Ordinal)) index = i;

        return index is { } start
            ? [.. stops.Skip(start).Take(limit)]
            : [.. stops.Where(s => s.Departure.Effective >= now).Take(limit)];
    }
}
