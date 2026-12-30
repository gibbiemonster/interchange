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

namespace Interchange.Domain.Realtime;

public sealed record RtPosition(double Latitude, double Longitude, float? Bearing, float? Speed, double? Odometer);

public sealed record RtCarriage(string? Id, string? Label, RtOccupancyStatus? OccupancyStatus, int? OccupancyPercentage, int Sequence);

public sealed record RtVehicle(
    string EntityId,
    RtTripDescriptor? Trip,
    RtVehicleDescriptor? Vehicle,
    RtPosition? Position,
    int? CurrentStopSequence,
    string? StopId,
    RtVehicleStopStatus? CurrentStatus,
    DateTimeOffset? Timestamp,
    RtCongestionLevel? CongestionLevel,
    RtOccupancyStatus? OccupancyStatus,
    int? OccupancyPercentage,
    IReadOnlyList<RtCarriage> Carriages,
    IReadOnlyDictionary<string, string> Extensions)
{
    public string Key => string.IsNullOrWhiteSpace(Vehicle?.Id) ? EntityId : Vehicle.Id;
}
