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

namespace Interchange.Api.GraphQL;

internal sealed class TripType : ObjectType<TripModel>
{
    protected override void Configure(IObjectTypeDescriptor<TripModel> d)
    {
        d.Name("Trip");
        d.Description(
            "Get one run of a vehicle on a service day, e.g. the 08:05 bus on Friday. Combine the schedule with realtime data, "
            + "and include runs that exist only in realtime data.");
        d.BindFieldsExplicitly();
        d.ImplementsNode().IdField(m => m.InternalId).ResolveNode(async (ctx, id) =>
            NodeIds.TrySplit(id, out var feed, out var local) && NodeIds.TryParseRun(local, out var key)
                ? await ctx.TripAsync(new TripInstanceQuery(feed, key.TripId, key.ServiceDate, key.StartTime))
                : null);
        d.Field(m => m.GtfsId).Description("Get the trip's ID in the feed's GTFS data (trip_id). Every run of the same scheduled trip shares it.")
            .Type<NonNullType<StringType>>();
        d.Field(m => m.TripId).Description("Get the value of gtfsId.").Deprecated("Use gtfsId.").Type<NonNullType<StringType>>();
        d.Field("scheduledTrip").Description("Get the scheduled trip this run follows. Null for runs that exist only in realtime data.")
            .Type<ScheduledTripType>().Resolve(async ctx => await ScheduledTripAsync(ctx));
        d.Field(m => m.ServiceDate)
            .Description("Get the service day the run belongs to. A run after midnight can belong to the previous day.").Type<NonNullType<DateType>>();
        d.Field(m => m.StartTime)
            .Description("Get the start time (HH:MM:SS since the start of the service day, can exceed 24:00:00) of a frequency-based or DUPLICATED run. Null otherwise.")
            .Type<StringType>();
        d.Field("route").Description("Get the run's route. Null when it is not in the schedule.").Type<RouteType>().Resolve(async ctx =>
        {
            var run = ctx.Parent<TripModel>();
            return await ctx.RouteOrNullAsync(run.Feed, run.RouteId, run.VersionId);
        });
        d.Field("headsign").Description("Get the destination text from the scheduled trip. Null for realtime-only runs or when the feed has none.")
            .Type<StringType>().Resolve(async ctx => (await ScheduledTripAsync(ctx))?.Headsign);
        d.Field(m => m.ScheduleRelationship).Description("Get how the run relates to the schedule. SCHEDULED when there is no usable realtime data for it.")
            .Type<NonNullType<TripScheduleRelationshipType>>();
        d.Field("stops").Description("List every stop of the run, in order.").Type<NonNullType<ListType<NonNullType<StopVisitType>>>>().Resolve(async ctx =>
        {
            var run = ctx.Parent<TripModel>();
            var view = run.View ?? await ctx.DataLoader<TripInstanceDataLoader>().LoadAsync(
                new TripInstanceQuery(run.Feed, run.Key.TripId, run.Key.ServiceDate, run.Key.StartTime), ctx.RequestAborted);
            return view?.Stops.Select(s => new VisitModel(s, run.Zone)).ToList() ?? [];
        });
        d.Field("vehicle").Description("Get the vehicle running the trip, when realtime data names one.").Type<VehicleType>().Resolve(async ctx =>
        {
            var run = ctx.Parent<TripModel>();
            return await ctx.VehicleAsync(run.Feed, run.VehicleKey);
        });
        d.Field("alerts").Description("List alerts informing the trip or its route, active now.")
            .Type<NonNullType<ListType<NonNullType<AlertType>>>>()
            .Resolve(async ctx =>
            {
                var run = ctx.Parent<TripModel>();
                return await ctx.AlertModelsAsync(new AlertTarget(run.Feed, RouteId: run.RouteId, TripId: run.Key.TripId));
            });
    }

    private static async Task<ScheduledTripModel?> ScheduledTripAsync(IResolverContext ctx)
    {
        var run = ctx.Parent<TripModel>();
        if (run.View?.Trip is { } loaded) return new ScheduledTripModel(loaded);
        if (run.VersionId is not { } version) return null;
        var row = await ctx.DataLoader<ScheduledTripByVersionDataLoader>().LoadAsync(new VersionRef(version, run.Key.TripId), ctx.RequestAborted);
        return row is null ? null : new ScheduledTripModel(row);
    }
}
