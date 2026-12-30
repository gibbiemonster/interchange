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

using Interchange.Application.Query;

namespace Interchange.Api.GraphQL;

internal sealed class InformedEntityType : ObjectType<InformedEntityModel>
{
    protected override void Configure(IObjectTypeDescriptor<InformedEntityModel> d)
    {
        d.Name("InformedEntity");
        d.Description("Get an entity an alert applies to. Fields the alert does not narrow by are null. Together, the non-null fields describe one selection.");
        d.BindFieldsExplicitly();
        d.Field("route").Description("Get the route, or null if it is not part of this selection or not in the schedule.").Type<RouteType>().Resolve(async ctx =>
        {
            var entity = ctx.Parent<InformedEntityModel>();
            return await ctx.RouteOrNullAsync(entity.Feed, entity.RouteId);
        });
        d.Field(m => m.Mode).Description("Get every route of this mode.").Type<ModeType>();
        d.Field(m => m.DirectionId).Description("Get the direction of travel on the route: 0 or 1, as defined by the feed.").Type<IntType>();
        d.Field("scheduledTrip").Description("Get the scheduled trip, or null if it is not part of this selection or not in the schedule.")
            .Type<ScheduledTripType>().Resolve(async ctx =>
            {
                var entity = ctx.Parent<InformedEntityModel>();
                return entity.Trip?.TripId is { } tripId ? await ctx.ScheduledTripAsync(entity.Feed, tripId) : null;
            });
        d.Field("trip").Description("Get the dated run when the alert names a service date, or null otherwise.").Type<TripType>().Resolve(async ctx =>
        {
            var entity = ctx.Parent<InformedEntityModel>();
            return entity.Trip is { TripId: { } tripId, StartDate: { } date } trip
                ? await ctx.TripAsync(new TripInstanceQuery(entity.Feed, tripId, date, trip.StartTime))
                : null;
        });
        d.Field("stop").Description("Get the stop, or null if it is not part of this selection or not in the schedule.").Type<StopType>().Resolve(async ctx =>
        {
            var entity = ctx.Parent<InformedEntityModel>();
            return entity.StopId is { } stopId ? await ctx.StopOrNullAsync(entity.Feed, stopId) : null;
        });
    }
}
