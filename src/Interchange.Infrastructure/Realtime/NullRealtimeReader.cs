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
using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;

namespace Interchange.Infrastructure.Realtime;

internal sealed class NullRealtimeReader : IRealtimeReader
{
    public Task<RealtimeGeneration?> GetCurrentAsync(FeedSlug feed, CancellationToken ct) => Task.FromResult<RealtimeGeneration?>(null);

    public Task<IReadOnlyList<ResolvedTrip>> GetTripsAsync(RealtimeGeneration generation, IReadOnlyCollection<TripInstanceKey> keys, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ResolvedTrip>>([]);

    public Task<IReadOnlyList<ResolvedTrip>> GetTripsAtStopsAsync(RealtimeGeneration generation, IReadOnlyCollection<string> stopIds, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ResolvedTrip>>([]);

    public Task<IReadOnlyList<ResolvedVehicle>> GetVehiclesAsync(RealtimeGeneration generation, IReadOnlyCollection<string> vehicleKeys, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ResolvedVehicle>>([]);

    public Task<IReadOnlyList<VehicleDistance>> GetVehiclesNearAsync(
        RealtimeGeneration generation, double lat, double lon, double radiusMeters, int limit, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<VehicleDistance>>([]);

    public Task<IReadOnlyList<RtAlert>> GetAlertsAsync(RealtimeGeneration generation, AlertQuery query, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<RtAlert>>([]);

    public Task<IReadOnlyList<RtAlert>> GetAlertsByIdAsync(RealtimeGeneration generation, IReadOnlyCollection<string> alertIds, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<RtAlert>>([]);
}
