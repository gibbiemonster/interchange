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

internal static class ArgumentValueExtensions
{
    public static NearbyArea NearbyArea(this IResolverContext context)
    {
        var lat = context.ArgumentValue<double>("lat");
        var lon = context.ArgumentValue<double>("lon");
        CheckPosition(lat, lon);
        var radius = context.ArgumentValue<int>("radius");
        if (radius < 0) throw ApiErrors.InvalidArgument("radius", "use a value of zero or more.");
        return new NearbyArea(lat, lon, QueryClamps.Radius(radius), context.LimitArgument());
    }

    /// <summary>Null unless both are given.</summary>
    public static SearchOrigin? SearchOriginArgument(this IResolverContext context)
    {
        if (context.ArgumentValue<double?>("lat") is not { } lat || context.ArgumentValue<double?>("lon") is not { } lon) return null;
        CheckPosition(lat, lon);
        return new SearchOrigin(lat, lon);
    }

    private const double MaxMapSpan = 10;

    public static MapArea MapAreaArgument(this IResolverContext context)
    {
        var area = new MapArea(context.ArgumentValue<double>("south"), context.ArgumentValue<double>("west"),
            context.ArgumentValue<double>("north"), context.ArgumentValue<double>("east"));
        CheckPosition(area.South, area.West);
        CheckPosition(area.North, area.East);
        if (area.North - area.South is <= 0 or > MaxMapSpan) throw ApiErrors.InvalidArgument("north", "use a value above south, spanning at most 10 degrees.");
        if (area.East - area.West is <= 0 or > MaxMapSpan) throw ApiErrors.InvalidArgument("east", "use a value above west, spanning at most 10 degrees.");
        return area;
    }

    private static void CheckPosition(double lat, double lon)
    {
        if (lat is < -90 or > 90 || double.IsNaN(lat)) throw ApiErrors.InvalidArgument("lat", "use a latitude between -90 and 90.");
        if (lon is < -180 or > 180 || double.IsNaN(lon)) throw ApiErrors.InvalidArgument("lon", "use a longitude between -180 and 180.");
    }

    public static int LimitArgument(this IResolverContext context)
    {
        var limit = context.ArgumentValue<int>("limit");
        return limit < 0 ? throw ApiErrors.InvalidArgument("limit", "use a value of zero or more.") : QueryClamps.Limit(limit);
    }

    public static TimeSpan WindowArgument(this IResolverContext context)
    {
        var window = context.ArgumentValue<TimeSpan>("window");
        return window < TimeSpan.Zero ? throw ApiErrors.InvalidArgument("window", "use a value of zero or more.") : QueryClamps.Window(window);
    }
}
