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

namespace Interchange.Api.GraphQL;

internal sealed class TripPlanType : ObjectType<TripPlanModel>
{
    protected override void Configure(IObjectTypeDescriptor<TripPlanModel> d)
    {
        d.Name("TripPlan");
        d.Description("Plan ways to get from one place to another.");
        d.BindFieldsExplicitly();
        d.Field(m => m.Options).Description("List trips to choose from, first to leave first. Empty when nothing suitable runs.")
            .Type<NonNullType<ListType<NonNullType<TripOptionType>>>>();
        d.Field(m => m.WalkMinutes)
            .Description("Get about how long walking the whole way takes, reckoned from the straight line. Null when an end's position is not known.").Type<IntType>();
    }
}

internal sealed class TripOptionType : ObjectType<TripOptionModel>
{
    /// <summary>For pricing: three rides, with the walks around them.</summary>
    private const int TypicalLegs = 7;

    protected override void Configure(IObjectTypeDescriptor<TripOptionModel> d)
    {
        d.Name("TripOption");
        d.Description("Read one way to go, at live times where they are known.");
        d.BindFieldsExplicitly();
        d.Field(m => m.Departure).Description("Get when to set off.").Type<NonNullType<DateTimeType>>();
        d.Field(m => m.Arrival).Description("Get when it gets there.").Type<NonNullType<DateTimeType>>();
        d.Field(m => m.Legs).Description("List its rides and walks, in order.").Type<NonNullType<ListType<NonNullType<TripLegType>>>>()
            .Directive(new ListSizeDirective(TypicalLegs, null, null, false, null));
    }
}

internal sealed class TripLegType : ObjectType<TripLegModel>
{
    protected override void Configure(IObjectTypeDescriptor<TripLegModel> d)
    {
        d.Name("TripLeg");
        d.Description("Read a ride, or a walk when board and alight are null.");
        d.BindFieldsExplicitly();
        d.Field(m => m.Departure).Description("Get when it starts.").Type<NonNullType<DateTimeType>>();
        d.Field(m => m.Arrival).Description("Get when it ends.").Type<NonNullType<DateTimeType>>();
        d.Field(m => m.Board).Description("Get the visit to board at. Null for a walk.").Type<StopVisitType>();
        d.Field(m => m.Alight).Description("Get the visit to alight at, by the same run. Null for a walk.").Type<StopVisitType>();
        d.Field(m => m.StaysSeated).Description("Get whether the vehicle carries on from the leg before, so riders need not get off.").Type<NonNullType<BooleanType>>();
        d.Field("from").Description("Get the stop it starts at. Null at a place that is not a stop.").Type<StopType>().Resolve(ctx => StopAsync(ctx, ctx.Parent<TripLegModel>().From));
        d.Field("to").Description("Get the stop it ends at. Null at a place that is not a stop.").Type<StopType>().Resolve(ctx => StopAsync(ctx, ctx.Parent<TripLegModel>().To));
    }

    private static async Task<StopModel?> StopAsync(IResolverContext ctx, RoutedStop stop) =>
        stop is { Feed: { } feed, StopId: { } id } ? await ctx.StopOrNullAsync(feed, id) : null;
}

internal sealed class TripEndInput
{
    public string? StopId { get; init; }
    public double? Lat { get; init; }
    public double? Lon { get; init; }
}

internal sealed class TripEndInputType : InputObjectType<TripEndInput>
{
    protected override void Configure(IInputObjectTypeDescriptor<TripEndInput> d)
    {
        d.Name("TripEnd");
        d.Description("Specify where a trip starts or ends: a stopId, or a lat and lon to walk from or to.");
        d.Field(m => m.StopId).Type<IdType>().Description("Specify a stop ID.");
        d.Field(m => m.Lat).Type<FloatType>().Description("Specify the latitude in decimal degrees (WGS 84). Also specify lon.");
        d.Field(m => m.Lon).Type<FloatType>().Description("Specify the longitude in decimal degrees (WGS 84). Also specify lat.");
    }
}

internal sealed record TripPlanModel(IReadOnlyList<TripOptionModel> Options, int? WalkMinutes);

internal sealed record TripOptionModel(DateTimeOffset Departure, DateTimeOffset Arrival, IReadOnlyList<TripLegModel> Legs);

internal sealed record TripLegModel(
    DateTimeOffset Departure, DateTimeOffset Arrival, VisitModel? Board, VisitModel? Alight, bool StaysSeated, RoutedStop From, RoutedStop To);

internal static class PlanTripResolver
{
    private const int MaxChangeMinutes = 30;

    public static async Task<TripPlanModel> ResolveAsync(IResolverContext ctx)
    {
        var (from, to) = (End(ctx, "from"), End(ctx, "to"));
        var query = new TripPlanQuery(
            from, to, ctx.ArgumentValue<DateTimeOffset?>("time"), ctx.ArgumentValue<bool>("arriveBy"),
            Math.Clamp(ctx.ArgumentValue<int>("limit"), 1, PlanTripHandler.MaxLimit), Math.Clamp(ctx.ArgumentValue<int>("changeMinutes"), 0, MaxChangeMinutes));
        if (query is { ArriveBy: true, Time: null }) throw ApiErrors.InvalidArgument("arriveBy", "provide a time to arrive by.");

        var start = await PointAsync(ctx, from);
        var end = await PointAsync(ctx, to);
        var walk = start is { } a && end is { } b ? PlanTripHandler.Walk(a, b) : (TimeSpan?)null;
        try
        {
            var options = await ctx.Service<PlanTripHandler>().HandleAsync(query, ctx.RequestAborted);
            var models = new List<TripOptionModel>(options.Count);
            foreach (var option in options) models.Add(await ModelAsync(ctx, option));
            return new TripPlanModel(models, walk is { } w ? (int)w.TotalMinutes : null);
        }
        catch (TripRouterUnavailableException ex)
        {
            throw ApiErrors.PlannerUnavailable(ex.Message);
        }
    }

    private static async Task<TripOptionModel> ModelAsync(IResolverContext ctx, PlannedOption option)
    {
        // Times are shown where the trip runs. An option always has a ride.
        var zone = await ctx.ZoneAsync(option.Legs.First(l => !l.IsWalk).Board!.Feed);
        var legs = option.Legs.Select(l => new TripLegModel(
            FeedTime.Local(l.Departs, zone)!.Value, FeedTime.Local(l.Arrives, zone)!.Value,
            l.Board is { } board ? new VisitModel(board, zone) : null, l.Alight is { } alight ? new VisitModel(alight, zone) : null,
            l.StaysSeated, l.From, l.To)).ToList();
        return new TripOptionModel(legs[0].Departure, legs[^1].Arrival, legs);
    }

    private static TripEnd End(IResolverContext ctx, string name)
    {
        var end = ctx.ArgumentValue<TripEndInput>(name);
        if (end.StopId is { } id)
        {
            if (!NodeIds.TryParse(id, out var type, out var internalId)) throw ApiErrors.InvalidId(id);
            if (type != NodeIds.Stop) throw ApiErrors.WrongIdType(id, type, NodeIds.Stop);
            return NodeIds.TrySplit(internalId, out var feed, out var local) ? TripEnd.AtStop(feed, local) : throw ApiErrors.InvalidId(id);
        }
        if (end is not { Lat: { } lat, Lon: { } lon }) throw ApiErrors.InvalidArgument(name, "provide a stopId, or both lat and lon.");
        if (!(Math.Abs(lat) <= 90 && Math.Abs(lon) <= 180)) throw ApiErrors.InvalidArgument(name, "use a lat between -90 and 90, and a lon between -180 and 180.");
        return TripEnd.AtPoint(lat, lon);
    }

    private static async Task<Interchange.Domain.Schedule.Maps.MapPoint?> PointAsync(IResolverContext ctx, TripEnd end)
    {
        if (end.Point is { } point) return point;
        var stop = await ctx.StopOrNullAsync(end.Feed!, end.StopId!);
        return stop is null ? throw ApiErrors.InvalidArgument("stopId", "use an existing stop.")
            : stop is { Lat: { } lat, Lon: { } lon } ? new(lat, lon) : null;
    }
}
