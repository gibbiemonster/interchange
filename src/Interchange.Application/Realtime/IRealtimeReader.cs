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
using Interchange.Domain.Registry;

namespace Interchange.Application.Realtime;

public sealed record RealtimeGeneration(FeedSlug Feed, long Number, RealtimeMeta Meta);

public sealed record AlertQuery(
    IReadOnlyCollection<string> RouteIds,
    IReadOnlyCollection<string> StopIds,
    IReadOnlyCollection<string> TripIds,
    IReadOnlyCollection<string> AgencyIds);

public sealed record VehicleDistance(ResolvedVehicle Vehicle, double DistanceMeters);

public interface IRealtimeReader
{
    Task<RealtimeGeneration?> GetCurrentAsync(FeedSlug feed, CancellationToken ct);

    Task<IReadOnlyList<ResolvedTrip>> GetTripsAsync(RealtimeGeneration generation, IReadOnlyCollection<TripInstanceKey> keys, CancellationToken ct);

    Task<IReadOnlyList<ResolvedTrip>> GetTripsAtStopsAsync(RealtimeGeneration generation, IReadOnlyCollection<string> stopIds, CancellationToken ct);

    Task<IReadOnlyList<ResolvedVehicle>> GetVehiclesAsync(RealtimeGeneration generation, IReadOnlyCollection<string> vehicleKeys, CancellationToken ct);

    Task<IReadOnlyList<VehicleDistance>> GetVehiclesNearAsync(
        RealtimeGeneration generation, double lat, double lon, double radiusMeters, int limit, CancellationToken ct);

    Task<IReadOnlyList<RtAlert>> GetAlertsAsync(RealtimeGeneration generation, AlertQuery query, CancellationToken ct);

    Task<IReadOnlyList<RtAlert>> GetAlertsByIdAsync(RealtimeGeneration generation, IReadOnlyCollection<string> alertIds, CancellationToken ct);
}
