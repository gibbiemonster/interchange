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

internal sealed class TransitMapType : ObjectType<TransitMapModel>
{
    protected override void Configure(IObjectTypeDescriptor<TransitMapModel> d)
    {
        d.Name("TransitMap");
        d.Description("Read train, tram and ferry lines and their stations. Changes only when a feed's schedule changes.");
        d.BindFieldsExplicitly();
        d.Field(m => m.Lines).Description("List each line whole, including parts outside the area. A line published as one route per direction appears once.")
            .Type<NonNullType<ListType<NonNullType<MapLineType>>>>();
        d.Field(m => m.Stations).Description("List every station of every feed with a line in the area.").Type<NonNullType<ListType<NonNullType<MapStationType>>>>();
    }
}

internal sealed class MapLineType : ObjectType<MapLineModel>
{
    protected override void Configure(IObjectTypeDescriptor<MapLineModel> d)
    {
        d.Name("MapLine");
        d.Description("Read where a line runs.");
        d.BindFieldsExplicitly();
        d.Field(m => m.Route).Description("Get the line's route.").Type<NonNullType<RouteType>>();
        d.Field(m => m.Paths)
            .Description("Get the line in as few pieces as its branches allow. Each piece is an encoded polyline with 5 decimal places. Lines on the same track share their points there, in either order.")
            .Type<NonNullType<ListType<NonNullType<StringType>>>>();
    }
}

internal sealed class MapStationType : ObjectType<MapStationModel>
{
    protected override void Configure(IObjectTypeDescriptor<MapStationModel> d)
    {
        d.Name("MapStation");
        d.Description("Read a station on the map.");
        d.BindFieldsExplicitly();
        d.Field(m => m.StopId).Name("stopId").Description("Get the ID of its Stop.").Type<NonNullType<IdType>>();
        d.Field(m => m.Name).Description("Get the name riders see.").Type<StringType>();
        d.Field(m => m.Lat).Description("Get the latitude of its place on the track, in decimal degrees (WGS 84).").Type<NonNullType<FloatType>>();
        d.Field(m => m.Lon).Description("Get the longitude of its place on the track, in decimal degrees (WGS 84).").Type<NonNullType<FloatType>>();
        d.Field(m => m.RouteIds).Description("List the IDs of the routes in `lines` that stop here.").Type<NonNullType<ListType<NonNullType<IdType>>>>();
    }
}

internal sealed record TransitMapModel(IReadOnlyList<MapLineModel> Lines, IReadOnlyList<MapStationModel> Stations);

internal sealed record MapLineModel(RouteModel Route, IReadOnlyList<string> Paths);

internal sealed class MapStationModel(MapStationRow row)
{
    public string StopId => NodeIds.Format(NodeIds.Stop, NodeIds.Internal(row.Feed, row.StopId));
    public string? Name => row.Name;
    public double Lat => Math.Round(row.At.Lat, 5, MidpointRounding.AwayFromZero);
    public double Lon => Math.Round(row.At.Lon, 5, MidpointRounding.AwayFromZero);
    public IReadOnlyList<string> RouteIds => [.. row.RouteIds.Select(id => NodeIds.Format(NodeIds.Route, NodeIds.Internal(row.Feed, id)))];
}
