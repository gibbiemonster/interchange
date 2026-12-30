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

using HotChocolate.Resolvers;
using Interchange.Application.Query;
using Interchange.Domain.Realtime;

namespace Interchange.Api.GraphQL;

internal sealed class StopType : ObjectType<StopModel>
{
    protected override void Configure(IObjectTypeDescriptor<StopModel> d)
    {
        d.Name("Stop");
        d.Description("Read a place in the schedule: a stop or platform, a station, an entrance, or a point inside a station. See locationType.");
        d.BindFieldsExplicitly();
        d.ImplementsNode().IdField(m => m.InternalId).ResolveNode(async (ctx, id) =>
            NodeIds.TrySplit(id, out var feed, out var local) ? await ctx.StopOrNullAsync(feed, local) : null);
        d.Field(m => m.GtfsId).Description("Get the stop's ID in the feed's GTFS data (stop_id).").Type<NonNullType<StringType>>();
        d.Field("feed").Description("Get the feed the stop belongs to.").Type<NonNullType<FeedType>>()
            .Resolve(async ctx => await ctx.FeedAsync(ctx.Parent<StopModel>().Row.Feed));
        d.Field(m => m.Code).Description("Get the short code shown to riders at the stop, e.g. for text-message lookups. Null when the feed has none.")
            .Type<StringType>();
        d.Field(m => m.Name).Description("Get the name riders see. Null for some places inside stations.").Type<StringType>();
        d.Field(m => m.Description).Description("Get the extra description of the place. Null when the feed has none.").Type<StringType>();
        d.Field(m => m.Lat).Description("Get the latitude in decimal degrees (WGS 84). Null for some places inside stations.").Type<FloatType>();
        d.Field(m => m.Lon).Description("Get the longitude in decimal degrees (WGS 84). Null for some places inside stations.").Type<FloatType>();
        d.Field(m => m.LocationType).Description("Get the kind of place this is.").Type<NonNullType<LocationTypeType>>();
        d.Field(m => m.PlatformCode).Description("Get the platform or track shown to riders, e.g. \"2\" or \"G\". Null when the feed has none.").Type<StringType>();
        d.Field(m => m.WheelchairAccessible).Description("Get whether a wheelchair user can board here. Null when the feed does not say.").Type<BooleanType>();
        d.Field("parentStation").Description("Get the station this place is part of. Null when it is not in a station.").Type<StopType>().Resolve(async ctx =>
        {
            var stop = ctx.Parent<StopModel>().Row;
            return stop.ParentStation is { } parent ? await ctx.StopOrNullAsync(stop.Feed, parent, stop.VersionId) : null;
        });
        d.Field("childStops").Description("For a station, list the places inside it. Empty otherwise.").Type<NonNullType<ListType<NonNullType<StopType>>>>().Resolve(async ctx =>
        {
            var stop = ctx.Parent<StopModel>();
            var children = await ctx.DataLoader<ChildStopsDataLoader>().LoadAsync(stop.Ref, ctx.RequestAborted) ?? [];
            return children.Select(c => new StopModel(c)).ToList();
        });
        d.Field("routes").Description("List routes that serve this stop. A line published as one route per direction appears once.").Type<NonNullType<ListType<NonNullType<RouteType>>>>().Resolve(async ctx =>
        {
            var stop = ctx.Parent<StopModel>();
            var routes = await ctx.DataLoader<RoutesAtStopDataLoader>().LoadAsync(stop.Ref, ctx.RequestAborted) ?? [];
            var quirks = await ctx.QuirksAsync(stop.Row.Feed);
            return routes.Select(r => new RouteModel(r, quirks)).DistinctBy(r => r.LineKey).ToList();
        });
        d.Field("alerts").Description("List alerts informing this stop or its parent station, active now.")
            .Type<NonNullType<ListType<NonNullType<AlertType>>>>()
            .Resolve(async ctx =>
            {
                var stop = ctx.Parent<StopModel>().Row;
                return await ctx.AlertModelsAsync(new AlertTarget(stop.Feed, StopId: stop.StopId, ParentStopId: stop.ParentStation));
            });
        d.Field("departures")
            .Description("List departures from this stop in a time window, earliest first. Use realtime times when available. A station includes its child stops. Page with `after`.")
            .VisitArguments().Type<NonNullType<ListType<NonNullType<StopVisitType>>>>().LimitedList(20)
            .Resolve(ctx => VisitsAsync(ctx, StopVisitKind.Departures));
        d.Field("arrivals")
            .Description("List arrivals at this stop in a time window, earliest first. Use realtime times when available. A station includes its child stops. Page with `after`.")
            .VisitArguments().Type<NonNullType<ListType<NonNullType<StopVisitType>>>>().LimitedList(20)
            .Resolve(ctx => VisitsAsync(ctx, StopVisitKind.Arrivals));
    }

    private static async Task<object?> VisitsAsync(IResolverContext ctx, StopVisitKind kind)
    {
        var stop = ctx.Parent<StopModel>();
        var after = AfterArgument(ctx, kind);
        var from = after?.Time ?? ctx.ArgumentValue<DateTimeOffset?>("from")?.ToUniversalTime() ?? ctx.Service<RequestTime>().Now;
        var query = new DepartureBoardQuery(stop.Ref, from, ctx.WindowArgument(), ctx.LimitArgument(), kind, after);
        var visits = await ctx.DataLoader<StopVisitsDataLoader>().LoadAsync(query, ctx.RequestAborted) ?? [];
        var zone = await ctx.ZoneAsync(stop.Row.Feed);
        return visits.Select(v => new VisitModel(v, zone, kind)).ToList();
    }

    private static BoardPosition? AfterArgument(IResolverContext ctx, StopVisitKind kind)
    {
        if (ctx.ArgumentValue<string?>("after") is not { } cursor) return null;
        if (ctx.ArgumentValue<DateTimeOffset?>("from") is not null)
            throw ApiErrors.InvalidArgument("from", "omit `from` when paging with `after`. The cursor sets the start of the window.");
        return StopVisitCursor.TryDecode(cursor, kind, out var position)
            ? position
            : throw ApiErrors.InvalidArgument("after", $"use a {(kind == StopVisitKind.Departures ? "departures" : "arrivals")} cursor.");
    }
}
