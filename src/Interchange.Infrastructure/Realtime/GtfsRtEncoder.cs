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

using System.Globalization;
using Google.Protobuf;
using Interchange.Domain.Realtime;
using Proto = TransitRealtime;

namespace Interchange.Infrastructure.Realtime;

/// <summary>
/// Writes a feed's live trips back out as GTFS-realtime, for a trip planner to read. By now agencies' own quirks are smoothed over, their
/// files are one, and every trip is one of the timetable's.
/// </summary>
internal static class GtfsRtEncoder
{
    /// <summary>
    /// A delay holds until the next update, so a stop is left out while it's this close to the last one written. Planners work in minutes.
    /// </summary>
    private const int SameDelaySeconds = 20;

    public static byte[] Encode(ResolvedSnapshot snapshot, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var message = new Proto.FeedMessage
        {
            Header = new Proto.FeedHeader
            {
                GtfsRealtimeVersion = "2.0",
                Incrementality = Proto.FeedHeader.Types.Incrementality.FullDataset,
                Timestamp = (ulong)now.ToUnixTimeSeconds(),
            },
        };
        foreach (var trip in snapshot.Trips)
        {
            // Trips added on the day aren't in the timetable, so there's nothing for a planner to update.
            if (trip.VersionId is null || trip.Relationship is not (RtTripScheduleRelationship.Scheduled or RtTripScheduleRelationship.Unscheduled
                    or RtTripScheduleRelationship.Canceled or RtTripScheduleRelationship.Deleted)) continue;
            var update = Update(trip);
            if (trip.IsCanceled || update.StopTimeUpdate.Count > 0)
                message.Entity.Add(new Proto.FeedEntity { Id = trip.Key.ToString(), TripUpdate = update });
        }
        return message.ToByteArray();
    }

    private static Proto.TripUpdate Update(ResolvedTrip trip)
    {
        var descriptor = new Proto.TripDescriptor
        {
            TripId = trip.Key.TripId,
            StartDate = trip.Key.ServiceDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
            ScheduleRelationship = trip.IsCanceled
                ? Proto.TripDescriptor.Types.ScheduleRelationship.Canceled
                : Proto.TripDescriptor.Types.ScheduleRelationship.Scheduled,
        };
        if (trip.Key.StartTime is { } start) descriptor.StartTime = start.ToString();
        var update = new Proto.TripUpdate { Trip = descriptor };
        if (trip.Timestamp is { } timestamp) update.Timestamp = (ulong)timestamp.ToUnixTimeSeconds();
        if (trip.IsCanceled) return update;

        int? written = null;
        foreach (var stop in trip.Stops)
        {
            if (stop.Departure.Status == StopTimeStatus.Skipped || stop.Arrival.Status == StopTimeStatus.Skipped)
            {
                update.StopTimeUpdate.Add(Stop(stop, Proto.TripUpdate.Types.StopTimeUpdate.Types.ScheduleRelationship.Skipped));
                continue;
            }
            var (arrival, departure) = (Event(stop.Arrival), Event(stop.Departure));
            if (arrival is null && departure is null) continue;
            if (written is { } last && Near(stop.Arrival, last) && Near(stop.Departure, last)) continue;
            var changed = Stop(stop, Proto.TripUpdate.Types.StopTimeUpdate.Types.ScheduleRelationship.Scheduled);
            if (arrival is not null) changed.Arrival = arrival;
            if (departure is not null) changed.Departure = departure;
            update.StopTimeUpdate.Add(changed);
            written = Delay(stop.Departure) ?? Delay(stop.Arrival);
        }
        return update;
    }

    private static Proto.TripUpdate.Types.StopTimeUpdate Stop(
        ResolvedStopTime stop, Proto.TripUpdate.Types.StopTimeUpdate.Types.ScheduleRelationship relationship)
    {
        var update = new Proto.TripUpdate.Types.StopTimeUpdate { StopId = stop.StopId, ScheduleRelationship = relationship };
        if (stop.StopSequence is { } sequence) update.StopSequence = (uint)sequence;
        return update;
    }

    private static Proto.TripUpdate.Types.StopTimeEvent? Event(StopTimeEstimate time) =>
        time is { Source: not TimeSource.Schedule, Estimated: { } estimated }
            ? new Proto.TripUpdate.Types.StopTimeEvent { Time = estimated.ToUnixTimeSeconds() }
            : null;

    private static int? Delay(StopTimeEstimate time) =>
        time is { Source: not TimeSource.Schedule, Estimated: { } estimated, Scheduled: { } scheduled } ? (int)(estimated - scheduled).TotalSeconds : null;

    private static bool Near(StopTimeEstimate time, int last) => Delay(time) is { } delay && Math.Abs(delay - last) < SameDelaySeconds;
}
