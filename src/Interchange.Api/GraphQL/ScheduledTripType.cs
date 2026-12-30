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

internal sealed class ScheduledTripType : ObjectType<ScheduledTripModel>
{
    protected override void Configure(IObjectTypeDescriptor<ScheduledTripModel> d)
    {
        d.Name("ScheduledTrip");
        d.Description(
            "Read a trip as published in the schedule, without a date. It is the pattern a Trip runs on a given day. "
            + "Its ID resolves through the schedule in use, then through older schedule versions that are still kept.");
        d.BindFieldsExplicitly();
        d.ImplementsNode().IdField(m => m.InternalId).ResolveNode(async (ctx, id) =>
            NodeIds.TrySplit(id, out var feed, out var local) ? await ctx.ScheduledTripAsync(feed, local) : null);
        d.Field(m => m.GtfsId).Description("Get the trip's ID in the feed's GTFS data (trip_id).").Type<NonNullType<StringType>>();
        d.Field("route").Description("Get the route the trip belongs to.").Type<NonNullType<RouteType>>().Resolve(async ctx =>
        {
            var trip = ctx.Parent<ScheduledTripModel>().Row;
            return await ctx.RouteAsync(trip.Feed, trip.RouteId, trip.VersionId);
        });
        d.Field(m => m.Headsign).Description("Get the destination text shown on the vehicle. Null when the feed has none.").Type<StringType>();
        d.Field(m => m.ShortName).Description("Get the public trip number, e.g. a train number. Null when the feed has none.").Type<StringType>();
        d.Field(m => m.DirectionId).Description("Get the direction of travel on the route: 0 or 1, as defined by the feed. Null when not set.").Type<IntType>();
        d.Field(m => m.WheelchairAccessible).Description("Get whether the vehicle can carry a wheelchair. Null when the feed does not say.").Type<BooleanType>();
        d.Field(m => m.BikesAllowed).Description("Get whether bicycles are allowed on board. Null when the feed does not say.").Type<BooleanType>();
    }
}
