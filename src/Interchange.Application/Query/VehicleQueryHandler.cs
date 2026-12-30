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

namespace Interchange.Application.Query;

public sealed record VehicleView(
    FeedSlug Feed,
    ResolvedVehicle Vehicle,
    RealtimeStatus SourceStatus,
    ResolvedTrip? Trip,
    IReadOnlyList<ResolvedStopTime> NextStops);

public sealed record NearbyVehicle(FeedSlug Feed, ResolvedVehicle Vehicle, double DistanceMeters);

public sealed class VehicleQueryHandler(FeedDirectory feeds, IRealtimeReader realtime, TimeProvider clock)
{
    public async Task<VehicleView?> GetAsync(FeedSlug feed, string vehicleKey, int nextStopsLimit, CancellationToken ct) =>
        (await GetManyAsync(feed, [vehicleKey], nextStopsLimit, ct)).FirstOrDefault();

    public async Task<IReadOnlyList<VehicleView>> GetManyAsync(
        FeedSlug feed, IReadOnlyCollection<string> vehicleKeys, int nextStopsLimit, CancellationToken ct)
    {
        if (vehicleKeys.Count == 0) return [];
        var context = await feeds.GetAsync(feed, ct);
        if (context is null) return [];
        var generation = await realtime.GetCurrentAsync(feed, ct);
        if (generation is null) return [];
        var now = clock.GetUtcNow();
        var threshold = context.Feed.StalenessThreshold;

        var vehicles = (await realtime.GetVehiclesAsync(generation, vehicleKeys, ct))
            .Select(v => (Vehicle: v, Status: generation.Meta.SourceStatus(v.SourceId, threshold, now)))
            .Where(v => v.Status != RealtimeStatus.Down)
            .ToList();
        var tripKeys = vehicles.Select(v => v.Vehicle.Trip).OfType<TripInstanceKey>().Distinct().ToList();
        var trips = tripKeys.Count == 0
            ? []
            : (await realtime.GetTripsAsync(generation, tripKeys, ct))
                .Where(t => generation.Meta.IsUsable(t.SourceId, threshold, now))
                .ToDictionary(t => t.Key);

        return
        [
            .. vehicles.Select(v =>
            {
                var trip = v.Vehicle.Trip is { } key ? trips.GetValueOrDefault(key) : null;
                return new VehicleView(feed, v.Vehicle, v.Status, trip, NextStops(v.Vehicle.Vehicle, trip, now, nextStopsLimit));
            }),
        ];
    }

    public async Task<IReadOnlyList<NearbyVehicle>> NearbyAsync(double lat, double lon, double radiusMeters, int limit, CancellationToken ct)
    {
        if (limit <= 0) return [];
        var now = clock.GetUtcNow();
        var found = new List<NearbyVehicle>();
        foreach (var row in await feeds.ListAsync(ct))
        {
            if (row.RealtimeSources.Count == 0 || await feeds.GetAsync(row.Slug, ct) is not { } context) continue;
            var generation = await realtime.GetCurrentAsync(row.Slug, ct);
            if (generation is null) continue;
            foreach (var near in await realtime.GetVehiclesNearAsync(generation, lat, lon, radiusMeters, limit, ct))
                if (generation.Meta.SourceStatus(near.Vehicle.SourceId, context.Feed.StalenessThreshold, now) != RealtimeStatus.Down)
                    found.Add(new NearbyVehicle(row.Slug, near.Vehicle, near.DistanceMeters));
        }
        return
        [
            .. found
                .OrderBy(v => v.DistanceMeters)
                .ThenBy(v => v.Feed.Value, StringComparer.Ordinal)
                .ThenBy(v => v.Vehicle.Key, StringComparer.Ordinal)
                .Take(limit),
        ];
    }

    internal static IReadOnlyList<ResolvedStopTime> NextStops(RtVehicle vehicle, ResolvedTrip? trip, DateTimeOffset now, int limit) =>
        VehicleProgress.NextStops(vehicle, trip, now, QueryClamps.Limit(limit));
}
