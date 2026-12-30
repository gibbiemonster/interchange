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

using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Interchange.Application.Query;
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Timetable;
using Interchange.Infrastructure.Redis;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Interchange.Infrastructure.Query;

/// <summary>
/// The scheduled visits at a stop, kept in Redis an hour at a time, so that stop_times is read once per stop and hour
/// instead of once per request. Blocks are an hour because unpacking a busy station's whole day takes longer than asking
/// the database. A feed version never changes, so neither does a block: a new version has new keys, and old ones expire.
/// </summary>
internal sealed class StopHourCache(IConnectionMultiplexer redis, ILogger<StopHourCache> logger)
{
    private const int Hour = 3600;

    /// <summary>A longer window is rare, and better served by one query.</summary>
    private const int MostHours = 10;

    public delegate Task<IReadOnlyList<ScheduledVisitRow>> Loader(ScheduledVisitQuery query);

    public async Task<IReadOnlyList<ScheduledVisitRow>> GetAsync(ScheduledVisitQuery query, Loader load, CancellationToken ct)
    {
        var from = query.LookbackTripIds is { Count: > 0 } ? Math.Min(query.FromSeconds, query.LookbackFromSeconds) : query.FromSeconds;
        var first = Math.Max(0, from) / Hour;
        var count = Math.Max(0, query.ToSeconds) / Hour - first + 1;
        if (count is < 1 or > MostHours) return await load(query);

        var stopIds = query.StopIds.Distinct(StringComparer.Ordinal).ToArray();
        var services = Fingerprint(query.ServiceIds);
        var blocks = stopIds.SelectMany(_ => Enumerable.Range(first, count), (stop, hour) => (Stop: stop, Hour: hour)).ToArray();
        var keys = Array.ConvertAll(blocks, b => (RedisKey)RedisKeys.StopHour(query.VersionId.Value, services, b.Hour, b.Stop));

        var visits = new List<ScheduledVisitRow>?[blocks.Length];
        IDatabase db;
        try
        {
            db = redis.GetDatabase();
            var cached = await db.StringGetAsync(keys).WaitAsync(ct);
            for (var i = 0; i < cached.Length; i++)
                if (cached[i].HasValue && TryUnpack(cached[i]!, out var block)) visits[i] = block;
        }
        catch (Exception ex) when (IsRedisFailure(ex))
        {
            logger.LogWarning(ex, "Ask the database; the stop hour cache read failed.");
            return await load(query);
        }

        var missing = Enumerable.Range(0, blocks.Length).Where(i => visits[i] is null).ToArray();
        if (missing.Length > 0)
        {
            // One query for everything missing; it may bring along hours that weren't.
            var rows = (await load(new ScheduledVisitQuery(
                    query.VersionId, query.ServiceIds, [.. missing.Select(i => blocks[i].Stop).Distinct(StringComparer.Ordinal)],
                    missing.Min(i => blocks[i].Hour) * Hour, (missing.Max(i => blocks[i].Hour) + 1) * Hour - 1, int.MaxValue)))
                .ToLookup(r => (Stop: r.StopId, Hour: (r.Departure ?? r.Arrival)!.Value.TotalSeconds / Hour));
            foreach (var i in missing) visits[i] = [.. rows[blocks[i]]];
            await StoreAsync(db, missing.Select(i => (keys[i], Pack(visits[i]!))), ct);
        }
        return Cut(visits.SelectMany(v => v!), query);
    }

    /// <summary>The same rows, in the same order, as GetScheduledVisits.sql returns for the query.</summary>
    private static List<ScheduledVisitRow> Cut(IEnumerable<ScheduledVisitRow> visits, ScheduledVisitQuery query)
    {
        var lookback = query.LookbackTripIds is { Count: > 0 } trips ? trips.ToHashSet(StringComparer.Ordinal) : null;
        var window = new List<(int Seconds, ScheduledVisitRow Row)>();
        var earlier = new List<(int Seconds, ScheduledVisitRow Row)>();
        foreach (var row in visits)
        {
            if ((row.Departure ?? row.Arrival)?.TotalSeconds is not { } seconds) continue;
            if (seconds >= query.FromSeconds && seconds <= query.ToSeconds) window.Add((seconds, row));
            else if (seconds < query.FromSeconds && seconds >= query.LookbackFromSeconds && lookback?.Contains(row.TripId) == true)
                earlier.Add((seconds, row));
        }
        return [.. InOrder(window).Take(Math.Max(0, query.Limit)).Concat(earlier).OrderBy(v => v.Seconds)
            .ThenBy(v => v.Row.TripId, StringComparer.Ordinal).ThenBy(v => v.Row.StopSequence).Select(v => v.Row)];

        static IEnumerable<(int Seconds, ScheduledVisitRow Row)> InOrder(List<(int Seconds, ScheduledVisitRow Row)> rows) =>
            rows.OrderBy(v => v.Seconds).ThenBy(v => v.Row.TripId, StringComparer.Ordinal).ThenBy(v => v.Row.StopSequence);
    }

    private async Task StoreAsync(IDatabase db, IEnumerable<(RedisKey Key, byte[] Value)> entries, CancellationToken ct)
    {
        try
        {
            var batch = db.CreateBatch();
            var writes = entries.Select(e => batch.StringSetAsync(e.Key, e.Value, RedisKeys.StopHourTtl)).ToArray();
            batch.Execute();
            await Task.WhenAll(writes).WaitAsync(ct);
        }
        catch (Exception ex) when (IsRedisFailure(ex))
        {
            logger.LogWarning(ex, "Check the stop hour cache write.");
        }
    }

    /// <summary>Which services run says which day it is, and lets days with the same service share an entry.</summary>
    private static string Fingerprint(IReadOnlyCollection<string> serviceIds)
    {
        var text = string.Join('\n', serviceIds.Order(StringComparer.Ordinal));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)).AsSpan(0, 10));
    }

    private static bool IsRedisFailure(Exception ex) => ex is RedisException or TimeoutException;

    /// <summary>A visit without its stop, which the key has, under short names. Most of the rest repeats, so it compresses well.</summary>
    private sealed record Packed(
        string T, string R, string S, int? D, string? H, int Q, int? A, int? P, BoardingRule U, BoardingRule O, bool F, bool L, int B, string I);

    private static byte[] Pack(List<ScheduledVisitRow> block)
    {
        using var output = new MemoryStream();
        using (var brotli = new BrotliStream(output, CompressionLevel.Fastest))
        {
            JsonSerializer.Serialize(brotli, block.Select(v => new Packed(
                v.TripId, v.RouteId, v.ServiceId, v.DirectionId, v.Headsign, v.StopSequence, v.Arrival?.TotalSeconds, v.Departure?.TotalSeconds,
                v.PickupType, v.DropOffType, v.IsFirstStop, v.IsLastStop, v.FirstDeparture.TotalSeconds, v.StopId)));
        }
        return output.ToArray();
    }

    private static bool TryUnpack(byte[] value, out List<ScheduledVisitRow> block)
    {
        try
        {
            using var brotli = new BrotliStream(new MemoryStream(value), CompressionMode.Decompress);
            block = [.. (JsonSerializer.Deserialize<Packed[]>(brotli) ?? []).Select(p => new ScheduledVisitRow(
                p.T, p.R, p.S, p.D, p.H, p.I, p.Q, Time(p.A), Time(p.P), p.U, p.O, p.F, p.L, ServiceTime.FromSeconds(p.B)))];
            return true;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or InvalidDataException)
        {
            block = null!;
            return false;
        }

        static ServiceTime? Time(int? seconds) => seconds is { } s ? ServiceTime.FromSeconds(s) : null;
    }
}
