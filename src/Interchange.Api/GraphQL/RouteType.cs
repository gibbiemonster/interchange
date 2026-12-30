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

namespace Interchange.Api.GraphQL;

internal sealed class RouteType : ObjectType<RouteModel>
{
    protected override void Configure(IObjectTypeDescriptor<RouteModel> d)
    {
        d.Name("Route");
        d.Description("Read a named line or service that riders recognize, such as the A train or bus 20.");
        d.BindFieldsExplicitly();
        d.ImplementsNode().IdField(m => m.InternalId).ResolveNode(async (ctx, id) =>
            NodeIds.TrySplit(id, out var feed, out var local) ? await ctx.RouteOrNullAsync(feed, local) : null);
        d.Field(m => m.GtfsId).Description("Get the route's ID in the feed's GTFS data (route_id).").Type<NonNullType<StringType>>();
        d.Field("feed").Description("Get the feed the route belongs to.").Type<NonNullType<FeedType>>()
            .Resolve(async ctx => await ctx.FeedAsync(ctx.Parent<RouteModel>().Row.Feed));
        d.Field(m => m.Name).Description("Get the name a rider says out loud, e.g. \"Red\", \"A\" or \"6 Express\".").Type<NonNullType<StringType>>();
        d.Field(m => m.Description).Description("Get more context than the name, usually the long name. Null when it adds nothing.").Type<StringType>();
        d.Field(m => m.Mode).Description("Get the kind of vehicle that serves the route.").Type<NonNullType<ModeType>>();
        d.Field(m => m.Badge).Description("Get how the route is drawn on signs.").Type<NonNullType<BadgeType>>();
        d.Field(m => m.Url).Description("Get the web page about the route. Null when the feed has none.").Type<StringType>();
        d.Field("alerts").Description("List alerts informing this route, active now.").Type<NonNullType<ListType<NonNullType<AlertType>>>>().Resolve(async ctx =>
        {
            var route = ctx.Parent<RouteModel>().Row;
            return await ctx.AlertModelsAsync(new AlertTarget(route.Feed, RouteId: route.RouteId));
        });
    }
}
