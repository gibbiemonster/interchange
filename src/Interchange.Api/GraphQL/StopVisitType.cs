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

internal sealed class StopVisitType : ObjectType<VisitModel>
{
    protected override void Configure(IObjectTypeDescriptor<VisitModel> d)
    {
        d.Name("StopVisit");
        d.Description("Read one run calling at one stop, with its arrival and departure there.");
        d.BindFieldsExplicitly();
        d.Field("stop").Description("Get the stop. For a station board, get the platform.").Type<NonNullType<StopType>>().Resolve(async ctx =>
        {
            var visit = ctx.Parent<VisitModel>().Visit;
            return await ctx.StopAsync(visit.Feed, visit.StopId, visit.VersionId);
        });
        d.Field(m => m.Trip).Description("Get the run that makes this visit.").Type<NonNullType<TripType>>();
        d.Field("route").Description("Get the run's route. Null when it is not in the schedule. Same as trip.route.").Type<RouteType>().Resolve(async ctx =>
        {
            var visit = ctx.Parent<VisitModel>().Visit;
            return await ctx.RouteOrNullAsync(visit.Feed, visit.RouteId, visit.VersionId);
        });
        d.Field(m => m.Headsign).Description("Get the destination text shown at this stop. Falls back to the trip's headsign. Null when the feed has none.")
            .Type<StringType>();
        d.Field(m => m.StopSequence).Description("Get the order of this stop in the trip. The order increases along the trip but need not be consecutive. Null when realtime data gives none.").Type<IntType>();
        d.Field(m => m.Arrival).Description("Get the arrival at the stop.").Type<NonNullType<StopTimeEstimateType>>();
        d.Field(m => m.Departure).Description("Get the departure from the stop.").Type<NonNullType<StopTimeEstimateType>>();
        d.Field(m => m.Pickup).Description("Get whether riders can board here.").Type<NonNullType<BoardingRuleType>>();
        d.Field(m => m.DropOff).Description("Get whether riders can leave the vehicle here.").Type<NonNullType<BoardingRuleType>>();
        d.Field("vehicle").Description("Get the vehicle running the trip, when realtime data names one.").Type<VehicleType>().Resolve(async ctx =>
        {
            var visit = ctx.Parent<VisitModel>().Visit;
            return await ctx.VehicleAsync(visit.Feed, visit.VehicleKey);
        });
        d.Field(m => m.Cursor)
            .Description("Get the opaque position of this visit in a departures or arrivals list. Pass it as `after` to get the next page. Null elsewhere.")
            .Type<StringType>();
    }
}
