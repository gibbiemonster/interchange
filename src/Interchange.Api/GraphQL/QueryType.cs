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

using HotChocolate.CostAnalysis.Types;
using HotChocolate.Resolvers;
using Interchange.Application.Query;
using Interchange.Application.Registry;
using Interchange.Domain.Schedule.Timetable;

namespace Interchange.Api.GraphQL;

internal sealed class QueryType : ObjectType
{
    private const string TopN = "Return only the nearest results. Paging is not supported.";

    protected override void Configure(IObjectTypeDescriptor d)
    {
        d.Name("Query");
        d.Description("Read transit data.");

        d.Field("nearbyStops")
            .Description("List places where riders board (stops and platforms) within the radius, nearest first. " + TopN)
            .NearArguments(defaultRadius: 500)
            .Type<NonNullType<ListType<NonNullType<StopDistanceType>>>>().LimitedList(20)
            .Resolve(async ctx =>
            {
                var area = ctx.NearbyArea();
                var rows = await ctx.Service<IScheduleReadModel>().NearbyStopsAsync(area.Lat, area.Lon, area.RadiusMeters, area.Limit, ctx.RequestAborted);
                return rows.Select(r => new StopDistanceModel(new StopModel(r.Stop), r.DistanceMeters)).ToList();
            });

        d.Field("nearbyStations")
            .Description("List stations within the radius, nearest first. A stop outside any station counts as its own station. " + TopN)
            .NearArguments(defaultRadius: 500)
            .Type<NonNullType<ListType<NonNullType<StopDistanceType>>>>().LimitedList(20)
            .Resolve(async ctx =>
            {
                var area = ctx.NearbyArea();
                var rows = await ctx.Service<IScheduleReadModel>().NearbyStationsAsync(area.Lat, area.Lon, area.RadiusMeters, area.Limit, ctx.RequestAborted);
                return rows.Select(r => new StopDistanceModel(new StopModel(r.Stop), r.DistanceMeters)).ToList();
            });

        d.Field("nearbyVehicles")
            .Description("List vehicles with a known position within the radius, nearest first. " + TopN)
            .NearArguments(defaultRadius: 1000)
            .Type<NonNullType<ListType<NonNullType<VehicleDistanceType>>>>().LimitedList(20)
            .Resolve(ResolveNearbyVehiclesAsync);

        d.Field("searchStops")
            .Description("Search stations, and stops outside one, by name. Match every word of the query, or the start of one. Fall back to similar names. Sort the best match first, favoring busy stops and, given lat and lon, nearby ones. Return only the best matches. Paging is not supported.")
            .Argument("query", a => a.Type<NonNullType<StringType>>()
                .Description($"Match this text against stop names. Fewer than 2 characters return nothing. Text after {QueryClamps.MaxSearchLength} characters is ignored."))
            .Argument("lat", a => a.Type<FloatType>().Description("Specify the rider's latitude to favor nearby stops. Also specify lon."))
            .Argument("lon", a => a.Type<FloatType>().Description("Specify the rider's longitude to favor nearby stops. Also specify lat."))
            .Type<NonNullType<ListType<NonNullType<StopType>>>>().LimitedList(20)
            .Resolve(async ctx =>
            {
                var rows = await ctx.Service<IScheduleReadModel>().SearchStopsAsync(
                    QueryClamps.SearchText(ctx.ArgumentValue<string>("query")), ctx.LimitArgument(), ctx.SearchOriginArgument(), ctx.RequestAborted);
                return rows.Select(r => new StopModel(r)).ToList();
            });

        d.Field("stop").Description("Get the stop with this ID, or null if none.")
            .Argument("id", a => a.Type<NonNullType<IdType>>().Description("Specify a stop ID."))
            .Type<StopType>()
            .Resolve(async ctx =>
            {
                var id = ctx.IdArgument(NodeIds.Stop);
                return await ctx.StopOrNullAsync(id.Feed, id.Local);
            });

        d.Field("route").Description("Get the route with this ID, or null if none.")
            .Argument("id", a => a.Type<NonNullType<IdType>>().Description("Specify a route ID."))
            .Type<RouteType>()
            .Resolve(async ctx =>
            {
                var id = ctx.IdArgument(NodeIds.Route);
                return await ctx.RouteOrNullAsync(id.Feed, id.Local);
            });

        d.Field("trip")
            .Description("Get a dated run, or null if none. Pass a Trip ID alone, or a ScheduledTrip ID with serviceDate and, for frequency-based trips, startTime.")
            .Argument("id", a => a.Type<NonNullType<IdType>>().Description("Specify a Trip ID or a ScheduledTrip ID."))
            .Argument("serviceDate", a => a.Type<DateType>().Description("Specify the service day of the run. Required with a ScheduledTrip ID. Omit it with a Trip ID."))
            .Argument("startTime", a => a.Type<StringType>()
                .Description("Specify the start time (H:MM:SS, can exceed 24:00:00) of a frequency-based run. Use only with a ScheduledTrip ID."))
            .Type<TripType>()
            .Resolve(ResolveTripAsync);

        d.Field("vehicle").Description("Get the vehicle with this ID, or null if it is not reported.")
            .Argument("id", a => a.Type<NonNullType<IdType>>().Description("Specify a vehicle ID."))
            .Type<VehicleType>()
            .Resolve(async ctx =>
            {
                var id = ctx.IdArgument(NodeIds.Vehicle);
                return await ctx.VehicleAsync(id.Feed, id.Local);
            });

        d.Field("planTrip")
            .Description("Plan transit trips from one place to another, with live times. Fails with PLANNER_UNAVAILABLE when the planner cannot be reached.")
            .Argument("from", a => a.Type<NonNullType<TripEndInputType>>().Description("Specify where to start."))
            .Argument("to", a => a.Type<NonNullType<TripEndInputType>>().Description("Specify where to go."))
            .Argument("time", a => a.Type<DateTimeType>().Description("Specify when to leave, or when to arrive with arriveBy. Defaults to now."))
            .Argument("arriveBy", a => a.Type<NonNullType<BooleanType>>().DefaultValue(false).Description("Specify whether time is the arrival time."))
            .Argument("limit", a => a.Type<NonNullType<IntType>>().DefaultValue(5).Description($"Specify the maximum number of options, clamped to [1, {PlanTripHandler.MaxLimit}]."))
            .Argument("changeMinutes", a => a.Type<NonNullType<IntType>>().DefaultValue(3).Description("Specify the least time to allow for each change, in minutes."))
            .Type<NonNullType<TripPlanType>>()
            // Prices `options` by the limit asked for, rather than as a full page.
            .Directive(new ListSizeDirective(PlanTripHandler.MaxLimit, ["limit"], ["options"], false, 5))
            .Resolve(PlanTripResolver.ResolveAsync);

        d.Field("transitMap")
            .Description("Read train, tram and ferry lines in an area, for drawing on a map. Buses are left out.")
            .Argument("south", a => a.Type<NonNullType<FloatType>>().Description("Specify the lowest latitude, in decimal degrees (WGS 84)."))
            .Argument("west", a => a.Type<NonNullType<FloatType>>().Description("Specify the lowest longitude, in decimal degrees (WGS 84)."))
            .Argument("north", a => a.Type<NonNullType<FloatType>>().Description("Specify the highest latitude. At most 10 degrees above south."))
            .Argument("east", a => a.Type<NonNullType<FloatType>>().Description("Specify the highest longitude. At most 10 degrees above west."))
            .Type<NonNullType<TransitMapType>>()
            .Resolve(async ctx =>
            {
                var map = await ctx.Service<TransitMapHandler>().GetAsync(ctx.MapAreaArgument(), ctx.RequestAborted);
                var lines = new List<MapLineModel>(map.Lines.Count);
                foreach (var line in map.Lines) lines.Add(new MapLineModel(new RouteModel(line.Route, await ctx.QuirksAsync(line.Route.Feed)), line.Paths));
                return new TransitMapModel(lines, [.. map.Stations.Select(s => new MapStationModel(s))]);
            });

        d.Field("orgs").Description("List every organization that publishes a feed.").Type<NonNullType<ListType<NonNullType<OrgType>>>>().Resolve(async ctx =>
            (await ctx.Service<IFeedCatalog>().ListOrgsAsync(ctx.RequestAborted)).Select(o => new OrgModel(o)).ToList());

        d.Field("feeds").Description("List every feed.").Type<NonNullType<ListType<NonNullType<FeedType>>>>().Resolve(async ctx =>
            await ctx.FeedModelsAsync(await ctx.Service<FeedDirectory>().ListAsync(ctx.RequestAborted)));
    }

    private static async Task<List<VehicleDistanceModel>> ResolveNearbyVehiclesAsync(IResolverContext ctx)
    {
        var area = ctx.NearbyArea();
        var near = await ctx.Service<VehicleQueryHandler>().NearbyAsync(area.Lat, area.Lon, area.RadiusMeters, area.Limit, ctx.RequestAborted);
        var views = await ctx.DataLoader<VehicleDataLoader>().LoadAsync(
            [.. near.Select(n => new VehicleRef(n.Feed, n.Vehicle.Key))], ctx.RequestAborted);
        var result = new List<VehicleDistanceModel>(near.Count);
        for (var i = 0; i < near.Count; i++)
            if (views[i] is { } view) result.Add(new VehicleDistanceModel(new VehicleModel(view, await ctx.ZoneAsync(view.Feed)), near[i].DistanceMeters));
        return result;
    }

    private static async Task<TripModel?> ResolveTripAsync(IResolverContext ctx)
    {
        var id = ctx.IdArgument(NodeIds.Trip, NodeIds.ScheduledTrip);
        var serviceDate = ctx.ArgumentValue<DateOnly?>("serviceDate");
        var startTime = ctx.ArgumentValue<string?>("startTime");
        if (id.Type == NodeIds.Trip)
        {
            if (serviceDate is not null || startTime is not null)
                throw ApiErrors.InvalidArgument(serviceDate is not null ? "serviceDate" : "startTime", "omit it when id is a Trip ID. The ID already names the run.");
            NodeIds.TryParseRun(id.Local, out var key);
            return await ctx.TripAsync(new TripInstanceQuery(id.Feed, key.TripId, key.ServiceDate, key.StartTime));
        }

        if (serviceDate is null) throw ApiErrors.InvalidArgument("serviceDate", "provide it when id is a ScheduledTrip ID.");
        ServiceTime? start = null;
        if (startTime is not null)
            start = ServiceTime.TryParse(startTime, out var parsed) ? parsed : throw ApiErrors.InvalidArgument("startTime", "use the format H:MM:SS.");
        return await ctx.TripAsync(new TripInstanceQuery(id.Feed, id.Local, serviceDate, start));
    }
}
