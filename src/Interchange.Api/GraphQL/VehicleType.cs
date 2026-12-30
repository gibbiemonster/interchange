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
using Interchange.Domain.Realtime;

namespace Interchange.Api.GraphQL;

internal sealed class VehicleType : ObjectType<VehicleModel>
{
    protected override void Configure(IObjectTypeDescriptor<VehicleModel> d)
    {
        d.Name("Vehicle");
        d.Description("Read a vehicle in service, as reported by realtime data. Its ID can change between polls when the feed gives no stable vehicle ID.");
        d.BindFieldsExplicitly();
        d.ImplementsNode().IdField(m => m.InternalId).ResolveNode(async (ctx, id) =>
            NodeIds.TrySplit(id, out var feed, out var local) ? await ctx.VehicleAsync(feed, local) : null);
        d.Field(m => m.GtfsId).Description("Get the vehicle's ID in the feed's GTFS Realtime data. Null when the feed gives none.").Type<StringType>();
        d.Field(m => m.Number).Description("Get the number a rider can see on the vehicle (bus number, train ID). Null when the feed has none.")
            .Type<StringType>();
        d.Field("feed").Description("Get the feed that reports the vehicle.").Type<NonNullType<FeedType>>()
            .Resolve(async ctx => await ctx.FeedAsync(ctx.Parent<VehicleModel>().View.Feed));
        d.Field(m => m.Lat).Description("Get the latitude in decimal degrees (WGS 84). Null when the position is not known.").Type<FloatType>();
        d.Field(m => m.Lon).Description("Get the longitude in decimal degrees (WGS 84). Null when the position is not known.").Type<FloatType>();
        d.Field(m => m.Bearing).Description("Get the heading in degrees clockwise from true north (0–360). Null when not reported.").Type<FloatType>();
        d.Field(m => m.Speed).Description("Get the speed in metres per second. Null when not reported.").Type<FloatType>();
        d.Field(m => m.CurrentStatus).Description("Get where the vehicle is relative to currentStop. Null when not reported.").Type<VehicleStopStatusType>();
        d.Field(m => m.CurrentStopSequence).Description("Get the stopSequence of the current stop in the trip. Null when not reported.").Type<IntType>();
        d.Field("currentStop").Description("Get the stop the vehicle is at or heading to. Null when not reported.").Type<StopType>().Resolve(async ctx =>
        {
            var vehicle = ctx.Parent<VehicleModel>().View;
            return vehicle.Vehicle.Vehicle.StopId is { } stopId ? await ctx.StopOrNullAsync(vehicle.Feed, stopId, vehicle.Trip?.VersionId) : null;
        });
        d.Field(m => m.OccupancyStatus).Description("Get how full the vehicle is. Null when not reported.").Type<OccupancyStatusType>();
        d.Field(m => m.OccupancyPercentage).Description("Get how full the vehicle is, as a percentage of its capacity. Can exceed 100. Null when not reported.")
            .Type<IntType>();
        d.Field(m => m.CongestionLevel).Description("Get the traffic around the vehicle. Null when not reported.").Type<CongestionLevelType>();
        d.Field(m => m.Timestamp).Description("Get when the vehicle's position was measured. Null when not reported.").Type<DateTimeType>();
        d.Field("trip").Description("Get the run the vehicle is serving. Null when not known.").Type<TripType>().Resolve(async ctx =>
        {
            var vehicle = ctx.Parent<VehicleModel>();
            var view = vehicle.View;
            if (view.Trip is { } trip) return TripModel.From(view.Feed, trip, vehicle.Zone);
            return view.Vehicle.Trip is { } key
                ? await ctx.TripAsync(new TripInstanceQuery(view.Feed, key.TripId, key.ServiceDate, key.StartTime))
                : null;
        });
        d.Field("nextStops").Description("List the stops the vehicle will call at next, starting with its current stop.")
            .Type<NonNullType<ListType<NonNullType<StopVisitType>>>>().LimitedList(10)
            .Resolve(ctx =>
            {
                var vehicle = ctx.Parent<VehicleModel>();
                var view = vehicle.View;
                if (view.Trip is not { } trip) return Array.Empty<VisitModel>();
                var now = ctx.Service<RequestTime>().Now;
                var stops = trip.Stops.ToList();
                return view.NextStops
                    .Take(ctx.LimitArgument())
                    .Select(s => new VisitModel(StopVisits.FromTrip(view.Feed, trip, stops.IndexOf(s), now), vehicle.Zone))
                    .ToArray();
            });
        d.Field(m => m.Carriages).Description("List the vehicle's cars, front first. Empty when not reported.").Type<NonNullType<ListType<NonNullType<CarriageType>>>>();
    }
}
