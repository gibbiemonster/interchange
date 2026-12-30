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
using Npgsql;
using Interchange.Application.Query;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Maps;
using Interchange.Domain.Schedule.Timetable;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Query;

internal sealed class ScheduleReadModel(NpgsqlDataSource dataSource, StopHourCache? hours = null) : IScheduleReadModel
{
    private const int StationCandidateLimit = 5000;


    public async Task<IReadOnlyList<StopDistanceRow>> NearbyStopsAsync(double lat, double lon, double radiusMeters, int limit, CancellationToken ct)
    {
        if (limit <= 0 || radiusMeters < 0) return [];
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<StopRecord>(Command("Query.NearbyStops", new { lat, lon, radius = radiusMeters, limit }, ct));
        return [.. rows.Select(r => new StopDistanceRow(ToStop(r), r.Distance))];
    }

    public async Task<IReadOnlyList<StopDistanceRow>> NearbyStationsAsync(double lat, double lon, double radiusMeters, int limit, CancellationToken ct)
    {
        if (limit <= 0 || radiusMeters < 0) return [];
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<StopRecord>(Command(
            "Query.NearbyStations", new { lat, lon, radius = radiusMeters, limit, candidateLimit = StationCandidateLimit }, ct));
        return [.. rows.Select(r => new StopDistanceRow(ToStop(r), r.Distance))];
    }

    public async Task<IReadOnlyList<StopRow>> SearchStopsAsync(string text, int limit, SearchOrigin? near, CancellationToken ct)
    {
        var trimmed = QueryClamps.SearchText(text);
        if (trimmed.Length < 2 || limit <= 0) return [];
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<StopRecord>(Command("Query.SearchStops", new { text = trimmed, limit, lat = near?.Lat, lon = near?.Lon }, ct));
        return [.. rows.Select(ToStop)];
    }

    public async Task<IReadOnlyList<StopRow>> GetStopsAsync(IReadOnlyCollection<GtfsRef> stops, CancellationToken ct)
    {
        if (stops.Count == 0) return [];
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<StopRecord>(Command("Query.GetStops", Refs(stops), ct));
        return [.. rows.Select(ToStop)];
    }

    public async Task<IReadOnlyList<StopRow>> GetStopsByVersionAsync(FeedVersionId versionId, IReadOnlyCollection<string> stopIds, CancellationToken ct)
    {
        if (stopIds.Count == 0) return [];
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<StopRecord>(Command(
            "Query.GetStopsByVersion", new { version = versionId.Value, ids = stopIds.ToArray() }, ct));
        return [.. rows.Select(ToStop)];
    }

    public async Task<IReadOnlyList<StopRow>> GetChildStopsAsync(IReadOnlyCollection<GtfsRef> parentStations, CancellationToken ct)
    {
        if (parentStations.Count == 0) return [];
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<StopRecord>(Command("Query.GetChildStops", Refs(parentStations), ct));
        return [.. rows.Select(ToStop)];
    }


    public async Task<IReadOnlyList<RouteRow>> GetRoutesAsync(IReadOnlyCollection<GtfsRef> routes, CancellationToken ct)
    {
        if (routes.Count == 0) return [];
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<RouteRecord>(Command("Query.GetRoutes", Refs(routes), ct));
        return [.. rows.Select(ToRoute)];
    }

    public async Task<IReadOnlyList<RouteRow>> GetRoutesByVersionAsync(FeedVersionId versionId, IReadOnlyCollection<string> routeIds, CancellationToken ct)
    {
        if (routeIds.Count == 0) return [];
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<RouteRecord>(Command(
            "Query.GetRoutesByVersion", new { version = versionId.Value, ids = routeIds.ToArray() }, ct));
        return [.. rows.Select(ToRoute)];
    }

    public async Task<IReadOnlyList<StopRouteRow>> GetRoutesAtStopsAsync(FeedSlug feed, IReadOnlyCollection<string> stopIds, CancellationToken ct)
    {
        if (stopIds.Count == 0) return [];
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<StopRouteRecord>(Command(
            "Query.GetRoutesAtStops", new { feed = feed.Value, stopIds = stopIds.ToArray() }, ct));
        return [.. rows.Select(r => new StopRouteRow(r.StopId, ToRoute(r)))];
    }

    public async Task<IReadOnlyList<FeedSlug>> GetMappedFeedsAsync(MapArea area, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var slugs = await connection.QueryAsync<string>(Command("Query.GetMappedFeeds", new { area.South, area.West, area.North, area.East }, ct));
        return [.. slugs.Select(FeedSlug.Create)];
    }

    public async Task<IReadOnlyList<MapSegment>> GetMapSegmentsAsync(FeedVersionId versionId, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<MapSegmentRecord>(Command("Query.GetMapSegments", new { version = versionId.Value }, ct));
        return [.. rows.Select(r => new MapSegment(r.RouteId, r.FromStop, r.ToStop, r.Trips, [.. r.Points.Chunk(2).Select(p => new MapPoint(p[0], p[1]))]))];
    }

    public async Task<IReadOnlyList<TripRow>> GetTripsAsync(FeedVersionId versionId, IReadOnlyCollection<string> tripIds, CancellationToken ct)
    {
        if (tripIds.Count == 0) return [];
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var args = new { version = versionId.Value, tripIds = tripIds.ToArray() };
        var trips = (await connection.QueryAsync<TripRecord>(Command("Query.GetTrips", args, ct))).AsList();
        if (trips.Count == 0) return [];
        var frequencies = (await connection.QueryAsync<FrequencyRecord>(Command("Query.GetTripFrequencies", args, ct)))
            .ToLookup(f => f.TripId, StringComparer.Ordinal);

        return
        [
            .. trips.Select(t => new TripRow(
                FeedSlug.Create(t.Feed), new FeedVersionId(t.VersionId), t.TripId, t.RouteId, t.ServiceId, t.Headsign, t.ShortName,
                t.DirectionId, t.BlockId, t.ShapeId, GtfsCodes.YesNo(t.WheelchairAccessible), GtfsCodes.YesNo(t.BikesAllowed), Windows(frequencies[t.TripId]))),
        ];
    }

    public async Task<IReadOnlyList<TripStopRow>> GetTripStopsAsync(FeedVersionId versionId, string tripId, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<TripStopRecord>(Command("Query.GetTripStops", new { version = versionId.Value, tripId }, ct));
        return
        [
            .. rows.Select(r => new TripStopRow(
                r.StopSequence, r.StopId, r.StopName, r.StopHeadsign, Time(r.Arrival), Time(r.Departure),
                GtfsCodes.Boarding(r.PickupType), GtfsCodes.Boarding(r.DropOffType), r.Lat, r.Lon)),
        ];
    }


    public async Task<IReadOnlyList<ScheduledVisitRow>> GetScheduledVisitsAsync(ScheduledVisitQuery query, CancellationToken ct)
    {
        var lookbackTripIds = query.LookbackTripIds is { Count: > 0 } trips && query.LookbackFromSeconds < query.FromSeconds
            ? trips.ToArray()
            : [];
        var window = query.Limit > 0 && query.FromSeconds <= query.ToSeconds;
        if (query.StopIds.Count == 0 || query.ServiceIds.Count == 0 || (!window && lookbackTripIds.Length == 0)) return [];
        return hours is null ? await LoadVisitsAsync(query, lookbackTripIds, ct) : await hours.GetAsync(
            query, q => LoadVisitsAsync(q, ReferenceEquals(q, query) ? lookbackTripIds : [], ct), ct);
    }

    private async Task<IReadOnlyList<ScheduledVisitRow>> LoadVisitsAsync(ScheduledVisitQuery query, string[] lookbackTripIds, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<VisitRecord>(Command("Query.GetScheduledVisits", new
        {
            version = query.VersionId.Value,
            stopIds = query.StopIds.ToArray(),
            serviceIds = query.ServiceIds.ToArray(),
            fromSeconds = query.FromSeconds,
            toSeconds = query.ToSeconds,
            limit = Math.Max(0, query.Limit),
            lookbackTripIds,
            lookbackFromSeconds = query.LookbackFromSeconds,
        }, ct));
        return [.. rows.Select(ToVisit)];
    }

    public async Task<IReadOnlyList<FrequencyVisitRow>> GetFrequencyVisitsAsync(
        FeedVersionId versionId, IReadOnlyCollection<string> serviceIds, IReadOnlyCollection<string> stopIds, CancellationToken ct)
    {
        if (serviceIds.Count == 0 || stopIds.Count == 0) return [];
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var args = new { version = versionId.Value, serviceIds = serviceIds.ToArray(), stopIds = stopIds.ToArray() };
        var templates = (await connection.QueryAsync<VisitRecord>(Command("Query.GetFrequencyTemplates", args, ct))).AsList();
        if (templates.Count == 0) return [];

        var tripIds = templates.Select(t => t.TripId).Distinct(StringComparer.Ordinal).ToArray();
        var frequencies = (await connection.QueryAsync<FrequencyRecord>(
                Command("Query.GetTripFrequencies", new { version = versionId.Value, tripIds }, ct)))
            .ToLookup(f => f.TripId, StringComparer.Ordinal);

        var result = new List<FrequencyVisitRow>(templates.Count);
        foreach (var template in templates)
        {
            var windows = Windows(frequencies[template.TripId]);
            if (windows.Count == 0) continue;
            result.Add(new FrequencyVisitRow(ToVisit(template), windows));
        }
        return result;
    }


    private const int CommandTimeoutSeconds = 10;

    private static CommandDefinition Command(string sqlName, object? args, CancellationToken ct) =>
        new(Sql.Get(sqlName), args, commandTimeout: CommandTimeoutSeconds, cancellationToken: ct);

    private static object Refs(IReadOnlyCollection<GtfsRef> refs) => new
    {
        slugs = refs.Select(r => r.Feed.Value).ToArray(),
        ids = refs.Select(r => r.Id).ToArray(),
    };

    private static ServiceTime? Time(int? seconds) => seconds is >= 0 ? ServiceTime.FromSeconds(seconds.Value) : null;

    private static List<FrequencyWindow> Windows(IEnumerable<FrequencyRecord> rows) =>
        [.. rows.Select(f => FrequencyWindow.TryCreate(f.StartTime, f.EndTime, f.HeadwaySeconds, f.ExactTimes == 1)).OfType<FrequencyWindow>()];

    private static StopRow ToStop(StopRecord r) => new(
        FeedSlug.Create(r.Feed), new FeedVersionId(r.VersionId), r.StopId, r.Code, r.Name, r.Description, r.Lat, r.Lon,
        GtfsCodes.Location(r.LocationType), r.ParentStation, r.PlatformCode, GtfsCodes.YesNo(r.WheelchairBoarding), r.Timezone);

    private sealed class MapSegmentRecord
    {
        public required string RouteId { get; init; }
        public required string FromStop { get; init; }
        public required string ToStop { get; init; }
        public int Trips { get; init; }
        public required double[] Points { get; init; }
    }

    private static RouteRow ToRoute(RouteRecord r) => new(
        FeedSlug.Create(r.Feed), new FeedVersionId(r.VersionId), r.RouteId, r.AgencyId, r.ShortName, r.LongName, r.Description,
        r.RouteType, r.Color, r.TextColor, r.SortOrder, r.Url);

    private static ScheduledVisitRow ToVisit(VisitRecord r) => new(
        r.TripId, r.RouteId, r.ServiceId, r.DirectionId, r.Headsign, r.StopId, r.StopSequence, Time(r.Arrival), Time(r.Departure),
        GtfsCodes.Boarding(r.PickupType), GtfsCodes.Boarding(r.DropOffType), r.IsFirstStop, r.IsLastStop, ServiceTime.FromSeconds(Math.Max(0, r.FirstDeparture)));


    private class StopRecord
    {
        public string Feed { get; init; } = "";
        public long VersionId { get; init; }
        public string StopId { get; init; } = "";
        public string? Code { get; init; }
        public string? Name { get; init; }
        public string? Description { get; init; }
        public double? Lat { get; init; }
        public double? Lon { get; init; }
        public int LocationType { get; init; }
        public string? ParentStation { get; init; }
        public string? PlatformCode { get; init; }
        public int? WheelchairBoarding { get; init; }
        public string? Timezone { get; init; }
        public double Distance { get; init; }
    }

    private class RouteRecord
    {
        public string Feed { get; init; } = "";
        public long VersionId { get; init; }
        public string RouteId { get; init; } = "";
        public string? AgencyId { get; init; }
        public string? ShortName { get; init; }
        public string? LongName { get; init; }
        public string? Description { get; init; }
        public int RouteType { get; init; }
        public string? Color { get; init; }
        public string? TextColor { get; init; }
        public int? SortOrder { get; init; }
        public string? Url { get; init; }
    }

    private sealed class StopRouteRecord : RouteRecord
    {
        public string StopId { get; init; } = "";
    }

    private sealed class TripRecord
    {
        public string Feed { get; init; } = "";
        public long VersionId { get; init; }
        public string TripId { get; init; } = "";
        public string RouteId { get; init; } = "";
        public string ServiceId { get; init; } = "";
        public string? Headsign { get; init; }
        public string? ShortName { get; init; }
        public int? DirectionId { get; init; }
        public string? BlockId { get; init; }
        public string? ShapeId { get; init; }
        public int? WheelchairAccessible { get; init; }
        public int? BikesAllowed { get; init; }
    }

    private sealed class FrequencyRecord
    {
        public string TripId { get; init; } = "";
        public int StartTime { get; init; }
        public int? EndTime { get; init; }
        public int? HeadwaySeconds { get; init; }
        public int ExactTimes { get; init; }
    }

    private sealed class TripStopRecord
    {
        public int StopSequence { get; init; }
        public string StopId { get; init; } = "";
        public string? StopName { get; init; }
        public string? StopHeadsign { get; init; }
        public int? Arrival { get; init; }
        public int? Departure { get; init; }
        public int PickupType { get; init; }
        public int DropOffType { get; init; }
        public double? Lat { get; init; }
        public double? Lon { get; init; }
    }

    private sealed class VisitRecord
    {
        public string TripId { get; init; } = "";
        public string RouteId { get; init; } = "";
        public string ServiceId { get; init; } = "";
        public int? DirectionId { get; init; }
        public string? Headsign { get; init; }
        public string StopId { get; init; } = "";
        public int StopSequence { get; init; }
        public int? Arrival { get; init; }
        public int? Departure { get; init; }
        public int PickupType { get; init; }
        public int DropOffType { get; init; }
        public bool IsFirstStop { get; init; }
        public bool IsLastStop { get; init; }
        public int FirstDeparture { get; init; }
    }
}
