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

using StackExchange.Redis;
using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;
using Interchange.Infrastructure.Redis;

namespace Interchange.Infrastructure.Realtime.Redis;

internal sealed class GenerationBatch(IDatabase db, FeedSlug feed, long generation, TimeSpan ttl)
{
    private readonly IBatch _batch = db.CreateBatch();
    private readonly List<Task> _pending = [];
    private readonly List<RedisKey> _keys = [];
    private readonly List<RedisKey> _expiring = [];

    public static async Task<RedisKey[]> WriteAsync(IDatabase db, ResolvedSnapshot snapshot, long generation, TimeSpan ttl)
    {
        var batch = new GenerationBatch(db, snapshot.Feed, generation, ttl);
        batch.WriteMeta(snapshot.Meta);
        batch.WriteTrips(snapshot.Trips);
        batch.SetDocument(RedisKeys.TripUpdates(snapshot.Feed, generation), RedisTripUpdateFeed.Gzip(GtfsRtEncoder.Encode(snapshot, snapshot.Meta.PolledAt)));
        batch.WriteVehicles(snapshot.Vehicles);
        batch.WriteAlerts(snapshot.Alerts);
        return await batch.ExecuteAsync();
    }

    private void WriteMeta(RealtimeMeta meta) =>
        SetDocument(RedisKeys.Meta(feed, generation), PackedDoc.Pack(RealtimeDocMapper.ToDoc(meta, generation)));

    private void WriteTrips(IReadOnlyList<ResolvedTrip> trips)
    {
        var stopSets = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var trip in trips)
        {
            var tripKey = trip.Key.ToString();
            SetDocument(RedisKeys.Trip(feed, generation, tripKey), PackedDoc.Pack(RealtimeDocMapper.ToDoc(trip)));
            foreach (var stop in trip.Stops)
            {
                Index(stopSets, stop.StopId, tripKey);
                if (!string.IsNullOrEmpty(stop.AssignedStopId)) Index(stopSets, stop.AssignedStopId, tripKey);
            }
        }
        foreach (var (stopId, members) in stopSets) AddSet(RedisKeys.StopTrips(feed, generation, stopId), members);
    }

    private void WriteVehicles(IReadOnlyList<ResolvedVehicle> vehicles)
    {
        var geo = new List<GeoEntry>();
        foreach (var vehicle in vehicles)
        {
            SetDocument(RedisKeys.Vehicle(feed, generation, vehicle.Key), PackedDoc.Pack(RealtimeDocMapper.ToDoc(vehicle)));
            if (vehicle.Vehicle.Position is { } p && Math.Abs(p.Latitude) <= RedisGeo.MaxLatitude)
                geo.Add(new GeoEntry(p.Longitude, p.Latitude, vehicle.Key));
        }
        if (geo.Count == 0) return;
        var key = (RedisKey)RedisKeys.VehicleGeo(feed, generation);
        _pending.Add(_batch.GeoAddAsync(key, [.. geo]));
        _expiring.Add(key);
    }

    private void WriteAlerts(IReadOnlyList<RtAlert> alerts)
    {
        if (alerts.Count == 0) return;
        var alertsKey = (RedisKey)RedisKeys.Alerts(feed, generation);
        _pending.Add(_batch.HashSetAsync(alertsKey,
            [.. alerts.Select(a => new HashEntry(a.Id, PackedDoc.Pack(RealtimeDocMapper.ToDoc(a))))]));
        _expiring.Add(alertsKey);

        var indexes = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var alert in alerts)
        {
            foreach (var entity in alert.InformedEntities)
            {
                if (entity.RouteId is { } routeId) Index(indexes, RedisKeys.AlertsByRoute(feed, generation, routeId), alert.Id);
                if (entity.StopId is { } stopId) Index(indexes, RedisKeys.AlertsByStop(feed, generation, stopId), alert.Id);
                if (entity.Trip?.TripId is { } tripId) Index(indexes, RedisKeys.AlertsByTrip(feed, generation, tripId), alert.Id);
                if (entity.AgencyId is { } agencyId) Index(indexes, RedisKeys.AlertsByAgency(feed, generation, agencyId), alert.Id);
            }
        }
        foreach (var (key, members) in indexes) AddSet(key, members);
    }

    private async Task<RedisKey[]> ExecuteAsync()
    {
        foreach (var key in _expiring) _pending.Add(_batch.KeyExpireAsync(key, ttl));
        _keys.AddRange(_expiring);
        _batch.Execute();
        await Task.WhenAll(_pending);
        return [.. _keys];
    }

    private void SetDocument(string key, RedisValue document)
    {
        _pending.Add(_batch.StringSetAsync(key, document, ttl));
        _keys.Add(key);
    }

    private void AddSet(string key, IEnumerable<string> members)
    {
        _pending.Add(_batch.SetAddAsync(key, [.. members.Order(StringComparer.Ordinal).Select(m => (RedisValue)m)]));
        _expiring.Add(key);
    }

    private static void Index(Dictionary<string, HashSet<string>> sets, string key, string member)
    {
        if (!sets.TryGetValue(key, out var members)) sets[key] = members = new HashSet<string>(StringComparer.Ordinal);
        members.Add(member);
    }
}
