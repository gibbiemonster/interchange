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

using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using Interchange.Application;
using Interchange.Application.Realtime;
using Interchange.Domain.Realtime;
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Timetable;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Realtime;

internal sealed class NpgsqlStopPatternProvider(NpgsqlDataSource dataSource, ILogger<NpgsqlStopPatternProvider> logger)
    : IStopPatternProvider
{
    private readonly AsyncMemo<FeedVersionId, StaticTripIndex> _cache = new();

    internal int Loads => _loads;

    private int _loads;

    public Task<StaticTripIndex> GetAsync(FeedVersionId versionId, CancellationToken ct) => _cache.GetOrLoadAsync(versionId, LoadAsync, ct);

    public void Evict(FeedVersionId versionId)
    {
        if (_cache.Evict(versionId)) logger.LogInformation("Evict stop patterns of feed version {VersionId}", versionId);
    }

    private async Task<StaticTripIndex> LoadAsync(FeedVersionId versionId)
    {
        Interlocked.Increment(ref _loads);
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var args = new { VersionId = versionId.Value };

        await using var connection = await dataSource.OpenConnectionAsync(CancellationToken.None);

        var frequencies = new Dictionary<string, List<FrequencyWindow>>(StringComparer.Ordinal);
        foreach (var row in await connection.QueryAsync<FrequencyRow>(new CommandDefinition(Sql.Get("Realtime.GetStopPatternFrequencies"), args)))
        {
            if (FrequencyWindow.TryCreate(row.StartTime, row.EndTime, row.HeadwaySeconds, row.ExactTimes) is not { } window)
            {
                logger.LogWarning("Skip invalid frequency window of trip {TripId} in version {VersionId}", row.TripId, versionId);
                continue;
            }
            if (!frequencies.TryGetValue(row.TripId, out var list)) frequencies[row.TripId] = list = [];
            list.Add(window);
        }

        var strings = new Dictionary<string, string>(StringComparer.Ordinal);
        string Shared(string value) => strings.TryAdd(value, value) ? value : strings[value];

        var trips = (await connection.QueryAsync<TripRow>(new CommandDefinition(Sql.Get("Realtime.GetStopPatternTrips"), args)))
            .Select(t => new StaticTrip(
                Shared(t.TripId), Shared(t.RouteId), t.DirectionId, Shared(t.ServiceId),
                frequencies.TryGetValue(t.TripId, out var windows) ? windows : []))
            .ToList();

        var pool = new StopPatternPool();
        var patterns = new List<StopPattern>(trips.Count);
        string? currentTrip = null;
        var stops = new List<PatternStop>();
        void Flush()
        {
            if (currentTrip is not null && stops.Count > 0) patterns.Add(pool.Create(Shared(currentTrip), stops));
            stops.Clear();
        }
        var rows = connection.QueryUnbufferedAsync<StopTimeRow>(Sql.Get("Realtime.GetStopPatternStopTimes"), args);
        await foreach (var row in rows)
        {
            if (!string.Equals(row.TripId, currentTrip, StringComparison.Ordinal))
            {
                Flush();
                currentTrip = row.TripId;
            }
            stops.Add(new PatternStop(row.StopSequence, row.StopId, Time(row.Arrival), Time(row.Departure),
                GtfsCodes.Boarding(row.PickupType), GtfsCodes.Boarding(row.DropOffType)));
        }
        Flush();

        var index = new StaticTripIndex(versionId, trips, patterns);
        logger.LogInformation(
            "Load stop patterns of feed version {VersionId}: {Trips} trips, {Patterns} patterns, {Shapes} shapes in {ElapsedMs:0} ms",
            versionId, index.TripCount, patterns.Count, pool.ShapeCount, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        return index;
    }

    private static ServiceTime? Time(int? seconds) => seconds is { } s && s >= 0 ? ServiceTime.FromSeconds(s) : null;

    private sealed record TripRow(string TripId, string RouteId, int? DirectionId, string ServiceId);

    private sealed record StopTimeRow(string TripId, int StopSequence, string StopId, int? Arrival, int? Departure, int PickupType, int DropOffType);

    private sealed record FrequencyRow(string TripId, int StartTime, int? EndTime, int? HeadwaySeconds, bool ExactTimes);
}
