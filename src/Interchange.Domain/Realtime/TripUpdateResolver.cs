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

public static class TripUpdateResolver
{
    public static ResolvedTrip Resolve(
        RtTripUpdate update, TripMatch match, RealtimeSourceId sourceId, DateTimeOffset? sourceHeaderTimestamp)
    {
        ArgumentNullException.ThrowIfNull(update);
        ArgumentNullException.ThrowIfNull(match);
        if (match.Outcome == TripMatchOutcome.Unmatched || match.Key is not { } key || match.Day is not { } day)
            throw new DomainException($"Resolve only matched trip updates; '{update.EntityId}' is unmatched ({match.UnmatchedReason}).");

        IReadOnlyList<ResolvedStopTime> stops;
        FeedVersionId? versionId = null;
        if (match.Outcome == TripMatchOutcome.Added)
        {
            stops = ResolveAdded(update);
        }
        else
        {
            if (match.Pattern is not { } pattern || match.Trip is null)
                throw new DomainException($"Match trip update '{update.EntityId}' to a static trip and pattern before resolving it.");
            versionId = day.Index.VersionId;
            stops = update.Trip.ScheduleRelationship is RtTripScheduleRelationship.Canceled or RtTripScheduleRelationship.Deleted
                ? ResolveCanceled(pattern, day.Anchor)
                : ResolveScheduled(update, pattern, day.Anchor);
        }

        return new ResolvedTrip(
            key,
            match.Trip?.RouteId ?? update.Trip.RouteId,
            match.Trip?.DirectionId ?? update.Trip.DirectionId,
            versionId,
            update.Trip.ScheduleRelationship,
            string.IsNullOrWhiteSpace(update.Vehicle?.Id) ? null : update.Vehicle.Id,
            update.Vehicle?.Label,
            update.Timestamp ?? sourceHeaderTimestamp,
            sourceId,
            stops,
            update.Extensions);
    }

    private static ResolvedStopTime[] ResolveCanceled(StopPattern pattern, DateTimeOffset anchor) =>
    [
        .. pattern.Stops.Select(p => new ResolvedStopTime(
            p.StopSequence, p.StopId,
            new StopTimeEstimate(ScheduledArrival(p, anchor), null, null, TimeSource.Realtime, StopTimeStatus.Canceled),
            new StopTimeEstimate(ScheduledDeparture(p, anchor), null, null, TimeSource.Realtime, StopTimeStatus.Canceled),
            p.PickupType, p.DropOffType, null, RtExtensions.None)),
    ];

    private static ResolvedStopTime[] ResolveAdded(RtTripUpdate update)
    {
        var stops = new List<ResolvedStopTime>(update.StopTimeUpdates.Count);
        foreach (var u in update.StopTimeUpdates)
        {
            if (string.IsNullOrWhiteSpace(u.StopId)) continue;

            StopTimeEstimate arrival, departure;
            if (u.ScheduleRelationship == RtStopScheduleRelationship.Skipped)
            {
                arrival = departure = new StopTimeEstimate(null, null, null, TimeSource.Realtime, StopTimeStatus.Skipped);
            }
            else
            {
                var arrivalTime = u.Arrival?.Time ?? u.Departure?.Time;
                var departureTime = u.Departure?.Time ?? u.Arrival?.Time;
                arrival = new StopTimeEstimate(null, arrivalTime, null, TimeSource.Realtime, StopTimeStatus.Added);
                departure = new StopTimeEstimate(null, departureTime, null, TimeSource.Realtime, StopTimeStatus.Added);
            }

            stops.Add(new ResolvedStopTime(u.StopSequence, u.StopId, arrival, departure, 0, 0, u.AssignedStopId, u.Extensions));
        }

        var result = stops.ToArray();
        Clamp(result);
        return result;
    }

    private static ResolvedStopTime[] ResolveScheduled(RtTripUpdate update, StopPattern pattern, DateTimeOffset anchor)
    {
        var byIndex = MapUpdates(update.StopTimeUpdates, pattern);
        var isDuplicate = update.Trip.ScheduleRelationship == RtTripScheduleRelationship.Duplicated;
        var scheduled = pattern.Stops;
        var result = new ResolvedStopTime[scheduled.Count];
        int? carry = update.Delay;

        for (var i = 0; i < result.Length; i++)
        {
            var p = scheduled[i];
            var schedArrival = ScheduledArrival(p, anchor);
            var schedDeparture = ScheduledDeparture(p, anchor);
            var u = byIndex[i];
            StopTimeEstimate arrival, departure;

            if (u is null || (u.ScheduleRelationship is RtStopScheduleRelationship.Scheduled or RtStopScheduleRelationship.Unscheduled
                              && !HasInformation(u.Arrival) && !HasInformation(u.Departure)))
            {
                arrival = Carried(schedArrival, carry);
                departure = Carried(schedDeparture, carry);
            }
            else if (u.ScheduleRelationship == RtStopScheduleRelationship.Skipped)
            {
                arrival = new StopTimeEstimate(schedArrival, null, null, TimeSource.Realtime, StopTimeStatus.Skipped);
                departure = new StopTimeEstimate(schedDeparture, null, null, TimeSource.Realtime, StopTimeStatus.Skipped);
            }
            else if (u.ScheduleRelationship == RtStopScheduleRelationship.NoData)
            {
                arrival = StopTimeEstimate.FromSchedule(schedArrival);
                departure = StopTimeEstimate.FromSchedule(schedDeparture);
                carry = null;
            }
            else
            {
                var a = FromEvent(u.Arrival, schedArrival);
                var d = FromEvent(u.Departure, schedDeparture);
                arrival = a ?? FromOther(d!, schedArrival);
                departure = d ?? FromOther(a!, schedDeparture);
                carry = departure.DelaySeconds ?? arrival.DelaySeconds;
            }

            if (isDuplicate)
            {
                if (arrival.Status != StopTimeStatus.Skipped) arrival = arrival with { Status = StopTimeStatus.Added };
                if (departure.Status != StopTimeStatus.Skipped) departure = departure with { Status = StopTimeStatus.Added };
            }

            result[i] = new ResolvedStopTime(
                p.StopSequence, p.StopId, arrival, departure, p.PickupType, p.DropOffType,
                u?.AssignedStopId, u?.Extensions ?? RtExtensions.None);
        }

        Clamp(result);
        return result;
    }

    private static RtStopTimeUpdate?[] MapUpdates(IReadOnlyList<RtStopTimeUpdate> updates, StopPattern pattern)
    {
        var byIndex = new RtStopTimeUpdate?[pattern.Stops.Count];
        var cursor = 0;
        foreach (var u in updates)
        {
            int? index = u.StopSequence is { } sequence
                ? pattern.IndexOfSequence(sequence)
                : string.IsNullOrEmpty(u.StopId) ? null : pattern.IndexOfStop(u.StopId, cursor);
            if (index is not { } i) continue;
            byIndex[i] = u;
            cursor = i + 1;
        }
        return byIndex;
    }

    private static bool HasInformation(RtStopTimeEvent? e) => e is not null && (e.Time is not null || e.Delay is not null);

    private static StopTimeEstimate Carried(DateTimeOffset? scheduled, int? carry) =>
        carry is { } delay
            ? new StopTimeEstimate(scheduled, scheduled?.AddSeconds(delay), delay, TimeSource.Propagated, StopTimeStatus.Scheduled)
            : StopTimeEstimate.FromSchedule(scheduled);

    private static StopTimeEstimate? FromEvent(RtStopTimeEvent? e, DateTimeOffset? scheduled)
    {
        if (e?.Time is { } time)
            return new StopTimeEstimate(scheduled, time, scheduled is { } s ? Delay(time, s) : e.Delay, TimeSource.Realtime, StopTimeStatus.Scheduled);
        if (e?.Delay is { } delay)
            return new StopTimeEstimate(scheduled, scheduled?.AddSeconds(delay), delay, TimeSource.Realtime, StopTimeStatus.Scheduled);
        return null;
    }

    private static StopTimeEstimate FromOther(StopTimeEstimate other, DateTimeOffset? scheduled)
    {
        if (other.DelaySeconds is { } delay && (scheduled is not null || other.Estimated is null))
            return new StopTimeEstimate(scheduled, scheduled?.AddSeconds(delay), delay, TimeSource.Realtime, StopTimeStatus.Scheduled);
        var estimated = other.Estimated;
        int? delaySeconds = estimated is { } e && scheduled is { } s ? Delay(e, s) : other.DelaySeconds;
        return new StopTimeEstimate(scheduled, estimated, delaySeconds, TimeSource.Realtime, StopTimeStatus.Scheduled);
    }

    private static void Clamp(ResolvedStopTime[] stops)
    {
        DateTimeOffset? floor = null;
        for (var i = 0; i < stops.Length; i++)
        {
            var stop = stops[i];
            if (stop.Arrival.Status is StopTimeStatus.Canceled or StopTimeStatus.Skipped) continue;

            var arrival = stop.Arrival;
            var departure = stop.Departure;
            if (arrival.Source != TimeSource.Schedule && arrival.Estimated is { } a)
                arrival = Raise(arrival, Max(a, floor));
            if (departure.Source != TimeSource.Schedule && departure.Estimated is { } d)
                departure = Raise(departure, Max(Max(d, floor), arrival.Estimated));

            if (!ReferenceEquals(arrival, stop.Arrival) || !ReferenceEquals(departure, stop.Departure))
                stops[i] = stop with { Arrival = arrival, Departure = departure };

            var predicted = departure.Source != TimeSource.Schedule && departure.Estimated is { } dep ? dep
                : arrival.Source != TimeSource.Schedule ? arrival.Estimated
                : null;
            if (predicted is { } effective) floor = Max(effective, floor);
        }
    }

    private static StopTimeEstimate Raise(StopTimeEstimate estimate, DateTimeOffset to)
    {
        if (estimate.Estimated == to) return estimate;
        return estimate with
        {
            Estimated = to,
            DelaySeconds = estimate.Scheduled is { } s ? Delay(to, s) : null,
            Source = estimate.Source == TimeSource.Realtime ? TimeSource.Propagated : estimate.Source,
        };
    }

    private static DateTimeOffset Max(DateTimeOffset value, DateTimeOffset? other) => other is { } o && o > value ? o : value;

    private static int Delay(DateTimeOffset estimated, DateTimeOffset scheduled) => (int)Math.Round((estimated - scheduled).TotalSeconds);

    private static DateTimeOffset? ScheduledArrival(PatternStop stop, DateTimeOffset anchor) => At(anchor, stop.Arrival ?? stop.Departure);

    private static DateTimeOffset? ScheduledDeparture(PatternStop stop, DateTimeOffset anchor) => At(anchor, stop.Departure ?? stop.Arrival);

    private static DateTimeOffset? At(DateTimeOffset anchor, ServiceTime? time) => time is { } t ? anchor.AddSeconds(t.TotalSeconds) : null;
}
