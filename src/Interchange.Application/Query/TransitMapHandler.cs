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

using Interchange.Domain.Quirks;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Maps;

namespace Interchange.Application.Query;

public readonly record struct MapArea(double South, double West, double North, double East);

/// <summary>A line, and the route that stands for it where an agency has one per direction.</summary>
public sealed record MapLineRow(RouteRow Route, IReadOnlyList<string> Paths);

public sealed record MapStationRow(FeedSlug Feed, string StopId, string? Name, MapPoint At, IReadOnlyList<string> RouteIds);

public sealed record TransitMapView(IReadOnlyList<MapLineRow> Lines, IReadOnlyList<MapStationRow> Stations);

/// <summary>
/// Lines come whole, so a map can keep them while it moves. A version's never change, so each is put together once and kept.
/// </summary>
public sealed class TransitMapHandler(IScheduleReadModel schedule, FeedDirectory feeds, IEnumerable<FeedQuirks> quirkSets)
{
    /// <summary>More than every feed's active version, so only replaced ones are dropped.</summary>
    private const int KeptMaps = 64;

    private readonly AsyncMemo<(FeedVersionId Version, string Quirks), TransitMapView> _maps = new(capacity: KeptMaps);

    public async Task<TransitMapView> GetAsync(MapArea area, CancellationToken ct)
    {
        var views = new List<TransitMapView>();
        foreach (var slug in await schedule.GetMappedFeedsAsync(area, ct))
        {
            if (await feeds.GetAsync(slug, ct) is not { Feed: { ActiveVersionId: { } version } feed }) continue;
            var quirks = FeedQuirks.Resolve(quirkSets, feed.Quirks);
            views.Add(await _maps.GetOrLoadAsync((version, quirks.Name), _ => BuildAsync(slug, version, quirks), ct));
        }
        return new TransitMapView([.. views.SelectMany(v => v.Lines)], [.. views.SelectMany(v => v.Stations)]);
    }

    private async Task<TransitMapView> BuildAsync(FeedSlug feed, FeedVersionId version, FeedQuirks quirks)
    {
        var segments = await schedule.GetMapSegmentsAsync(version, CancellationToken.None);
        var routes = (await schedule.GetRoutesByVersionAsync(version, [.. segments.Select(s => s.RouteId).Distinct(StringComparer.Ordinal)], CancellationToken.None))
            .OrderBy(r => r.SortOrder ?? int.MaxValue).ThenBy(r => r.ShortName, StringComparer.Ordinal).ThenBy(r => r.RouteId, StringComparer.Ordinal)
            .ToArray();
        var keys = routes.ToDictionary(r => r.RouteId, r => quirks.LineKey(r.Facts), StringComparer.Ordinal);
        // The first route of a line stands for it, as it does in a stop's list of routes.
        var standsFor = routes.DistinctBy(r => keys[r.RouteId]).ToDictionary(r => keys[r.RouteId], StringComparer.Ordinal);
        var order = routes.Select((r, i) => (r.RouteId, i)).ToDictionary(r => r.RouteId, r => r.i, StringComparer.Ordinal);

        var map = LineMap.Build([.. segments.Where(s => order.ContainsKey(s.RouteId)).OrderBy(s => order[s.RouteId])], id => keys[id]);
        var stops = (await schedule.GetStopsByVersionAsync(version, [.. map.Stations.Select(s => s.StopId)], CancellationToken.None))
            .ToDictionary(s => s.StopId, StringComparer.Ordinal);
        return new TransitMapView(
            [.. map.Lines.Select(l => new MapLineRow(standsFor[l.Key], [.. l.Paths.Select(EncodedPolyline.Encode)]))],
            [.. map.Stations.Select(s => new MapStationRow(
                feed, s.StopId, stops.GetValueOrDefault(s.StopId)?.Name, s.At, [.. s.LineKeys.Select(k => standsFor[k].RouteId)]))]);
    }
}
