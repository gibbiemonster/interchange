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
using StackExchange.Redis;
using Interchange.Application.Realtime;
using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;
using Interchange.Infrastructure.Realtime.Redis;
using Interchange.Infrastructure.Redis;

namespace Interchange.Infrastructure.Realtime;

internal sealed class RedisRealtimeReader(IConnectionMultiplexer redis) : IRealtimeReader
{
    public async Task<RealtimeGeneration?> GetCurrentAsync(FeedSlug feed, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(feed);
        ct.ThrowIfCancellationRequested();
        var db = redis.GetDatabase();
        var gen = await db.StringGetAsync(RedisKeys.Generation(feed));
        if (gen.IsNullOrEmpty || !long.TryParse((string?)gen, NumberStyles.None, CultureInfo.InvariantCulture, out var number)) return null;
        var meta = await db.StringGetAsync(RedisKeys.Meta(feed, number));
        if (meta.IsNullOrEmpty) return null;
        var doc = PackedDoc.Unpack<RealtimeMetaDoc>(meta);
        return new RealtimeGeneration(feed, number, RealtimeDocMapper.FromDoc(doc));
    }

    public async Task<IReadOnlyList<ResolvedTrip>> GetTripsAsync(
        RealtimeGeneration generation, IReadOnlyCollection<TripInstanceKey> keys, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(generation);
        ct.ThrowIfCancellationRequested();
        return await ReadTripsAsync(redis.GetDatabase(), generation, keys.Select(k => k.ToString()));
    }

    public async Task<IReadOnlyList<ResolvedTrip>> GetTripsAtStopsAsync(
        RealtimeGeneration generation, IReadOnlyCollection<string> stopIds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(generation);
        ct.ThrowIfCancellationRequested();
        var setKeys = Distinct(stopIds).Select(s => (RedisKey)RedisKeys.StopTrips(generation.Feed, generation.Number, s)).ToArray();
        if (setKeys.Length == 0) return [];
        var db = redis.GetDatabase();
        var members = await db.SetCombineAsync(SetOperation.Union, setKeys);
        return await ReadTripsAsync(db, generation, members.Select(m => (string)m!));
    }

    public async Task<IReadOnlyList<ResolvedVehicle>> GetVehiclesAsync(
        RealtimeGeneration generation, IReadOnlyCollection<string> vehicleKeys, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(generation);
        ct.ThrowIfCancellationRequested();
        var keys = Distinct(vehicleKeys).ToArray();
        if (keys.Length == 0) return [];
        var values = await redis.GetDatabase().StringGetAsync(
            [.. keys.Select(k => (RedisKey)RedisKeys.Vehicle(generation.Feed, generation.Number, k))]);
        return [.. values.Where(v => !v.IsNullOrEmpty).Select(v => RealtimeDocMapper.FromDoc(PackedDoc.Unpack<VehicleDoc>(v)))];
    }

    public async Task<IReadOnlyList<VehicleDistance>> GetVehiclesNearAsync(
        RealtimeGeneration generation, double lat, double lon, double radiusMeters, int limit, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(generation);
        ct.ThrowIfCancellationRequested();
        if (limit <= 0 || radiusMeters <= 0 || Math.Abs(lat) > RedisGeo.MaxLatitude || Math.Abs(lon) > 180) return [];
        var db = redis.GetDatabase();
        var hits = await db.GeoSearchAsync(
            RedisKeys.VehicleGeo(generation.Feed, generation.Number),
            lon, lat,
            new GeoSearchCircle(radiusMeters, GeoUnit.Meters),
            count: limit,
            demandClosest: true,
            order: Order.Ascending,
            options: GeoRadiusOptions.WithDistance);
        if (hits.Length == 0) return [];

        var values = await db.StringGetAsync(
            [.. hits.Select(h => (RedisKey)RedisKeys.Vehicle(generation.Feed, generation.Number, (string)h.Member!))]);
        var result = new List<VehicleDistance>(hits.Length);
        for (var i = 0; i < hits.Length; i++)
        {
            if (values[i].IsNullOrEmpty) continue;
            var vehicle = RealtimeDocMapper.FromDoc(PackedDoc.Unpack<VehicleDoc>(values[i]));
            result.Add(new VehicleDistance(vehicle, hits[i].Distance ?? 0));
        }
        return result;
    }

    public async Task<IReadOnlyList<RtAlert>> GetAlertsAsync(RealtimeGeneration generation, AlertQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(generation);
        ArgumentNullException.ThrowIfNull(query);
        ct.ThrowIfCancellationRequested();
        var (feed, n) = (generation.Feed, generation.Number);
        var setKeys = Distinct(query.RouteIds).Select(id => RedisKeys.AlertsByRoute(feed, n, id))
            .Concat(Distinct(query.StopIds).Select(id => RedisKeys.AlertsByStop(feed, n, id)))
            .Concat(Distinct(query.TripIds).Select(id => RedisKeys.AlertsByTrip(feed, n, id)))
            .Concat(Distinct(query.AgencyIds).Select(id => RedisKeys.AlertsByAgency(feed, n, id)))
            .Select(k => (RedisKey)k)
            .ToArray();
        if (setKeys.Length == 0) return [];
        var db = redis.GetDatabase();
        var ids = await db.SetCombineAsync(SetOperation.Union, setKeys);
        return await ReadAlertsAsync(db, generation, ids.Select(i => (string)i!));
    }

    public async Task<IReadOnlyList<RtAlert>> GetAlertsByIdAsync(
        RealtimeGeneration generation, IReadOnlyCollection<string> alertIds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(generation);
        ct.ThrowIfCancellationRequested();
        return await ReadAlertsAsync(redis.GetDatabase(), generation, alertIds);
    }

    private static async Task<IReadOnlyList<ResolvedTrip>> ReadTripsAsync(IDatabase db, RealtimeGeneration generation, IEnumerable<string> tripKeys)
    {
        var keys = Distinct(tripKeys).Select(k => (RedisKey)RedisKeys.Trip(generation.Feed, generation.Number, k)).ToArray();
        if (keys.Length == 0) return [];
        var values = await db.StringGetAsync(keys);
        return [.. values.Where(v => !v.IsNullOrEmpty).Select(v => RealtimeDocMapper.FromDoc(PackedDoc.Unpack<ResolvedTripDoc>(v)))];
    }

    private static async Task<IReadOnlyList<RtAlert>> ReadAlertsAsync(IDatabase db, RealtimeGeneration generation, IEnumerable<string> alertIds)
    {
        var ids = Distinct(alertIds).Select(id => (RedisValue)id).ToArray();
        if (ids.Length == 0) return [];
        var values = await db.HashGetAsync(RedisKeys.Alerts(generation.Feed, generation.Number), ids);
        return [.. values
            .Where(v => !v.IsNullOrEmpty)
            .Select(v => RealtimeDocMapper.FromDoc(PackedDoc.Unpack<AlertDoc>(v)))
            .OrderBy(a => a.Id, StringComparer.Ordinal)];
    }

    private static IEnumerable<string> Distinct(IEnumerable<string>? values) =>
        values is null ? [] : values.Where(v => !string.IsNullOrEmpty(v)).Distinct(StringComparer.Ordinal);
}
