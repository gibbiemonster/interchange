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

public sealed record ResolvedStopTime(
    int? StopSequence,
    string StopId,
    StopTimeEstimate Arrival,
    StopTimeEstimate Departure,
    BoardingRule PickupType,
    BoardingRule DropOffType,
    string? AssignedStopId,
    IReadOnlyDictionary<string, string> Extensions);

public sealed record ResolvedTrip(
    TripInstanceKey Key,
    string? RouteId,
    int? DirectionId,
    FeedVersionId? VersionId,
    RtTripScheduleRelationship Relationship,
    string? VehicleKey,
    string? VehicleLabel,
    DateTimeOffset? Timestamp,
    RealtimeSourceId SourceId,
    IReadOnlyList<ResolvedStopTime> Stops,
    IReadOnlyDictionary<string, string> Extensions)
{
    public bool IsCanceled => Relationship is RtTripScheduleRelationship.Canceled or RtTripScheduleRelationship.Deleted;

    public ResolvedStopTime? StopAt(int? stopSequence, string stopId)
    {
        if (stopSequence is { } sequence)
            foreach (var stop in Stops)
                if (stop.StopSequence == sequence) return stop;

        foreach (var stop in Stops)
            if (string.Equals(stop.StopId, stopId, StringComparison.Ordinal)) return stop;

        return null;
    }
}
