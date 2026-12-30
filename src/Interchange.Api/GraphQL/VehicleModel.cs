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

using Interchange.Application.Query;
using Interchange.Domain.Realtime;

namespace Interchange.Api.GraphQL;

internal sealed class VehicleModel(VehicleView view, TimeZoneInfo zone)
{
    private RtVehicle Rt => View.Vehicle.Vehicle;

    public VehicleView View { get; } = view;
    public TimeZoneInfo Zone { get; } = zone;
    public string InternalId => NodeIds.Internal(View.Feed, View.Vehicle.Key);
    public string? GtfsId => string.IsNullOrWhiteSpace(Rt.Vehicle?.Id) ? null : Rt.Vehicle.Id;

    public string? Number => string.IsNullOrWhiteSpace(Rt.Vehicle?.Label) ? null : Rt.Vehicle.Label;
    public double? Lat => Rt.Position?.Latitude;
    public double? Lon => Rt.Position?.Longitude;
    public double? Bearing => Rt.Position?.Bearing;
    public double? Speed => Rt.Position?.Speed;
    public RtVehicleStopStatus? CurrentStatus => Rt.CurrentStatus;
    public int? CurrentStopSequence => Rt.CurrentStopSequence;
    public RtOccupancyStatus? OccupancyStatus => Rt.OccupancyStatus;
    public int? OccupancyPercentage => Rt.OccupancyPercentage;
    public RtCongestionLevel? CongestionLevel => Rt.CongestionLevel;
    public DateTimeOffset? Timestamp => FeedTime.Local(Rt.Timestamp, Zone);

    public IReadOnlyList<CarriageModel> Carriages =>
        [.. Rt.Carriages.OrderBy(c => c.Sequence).Select(c => new CarriageModel(c.Id, c.Label, c.OccupancyStatus, c.OccupancyPercentage, c.Sequence))];
}
