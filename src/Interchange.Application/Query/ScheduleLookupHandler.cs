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

using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;

namespace Interchange.Application.Query;

public sealed class ScheduleLookupHandler(FeedDirectory feeds, IScheduleReadModel schedule)
{
    public async Task<IReadOnlyList<StopRow>> GetStopsAsync(IReadOnlyCollection<GtfsRef> stops, CancellationToken ct) =>
        await WithRetainedAsync(stops, await schedule.GetStopsAsync(stops, ct), schedule.GetStopsByVersionAsync, s => new GtfsRef(s.Feed, s.StopId), ct);

    public async Task<IReadOnlyList<RouteRow>> GetRoutesAsync(IReadOnlyCollection<GtfsRef> routes, CancellationToken ct) =>
        await WithRetainedAsync(routes, await schedule.GetRoutesAsync(routes, ct), schedule.GetRoutesByVersionAsync, r => new GtfsRef(r.Feed, r.RouteId), ct);

    public Task<IReadOnlyList<TripRow>> FindTripsInRetainedVersionsAsync(FeedSlug feed, IReadOnlyCollection<string> tripIds, CancellationToken ct) =>
        FindInRetainedVersionsAsync(feed, tripIds, schedule.GetTripsAsync, t => t.TripId, ct);

    private async Task<IReadOnlyList<T>> WithRetainedAsync<T>(
        IReadOnlyCollection<GtfsRef> requested, IReadOnlyList<T> active, VersionLoader<T> load, Func<T, GtfsRef> refOf, CancellationToken ct)
    {
        var found = active.Select(refOf).ToHashSet();
        var result = new List<T>(active);
        foreach (var feed in requested.Where(r => !found.Contains(r)).GroupBy(r => r.Feed))
            result.AddRange(await FindInRetainedVersionsAsync(feed.Key, [.. feed.Select(r => r.Id).Distinct(StringComparer.Ordinal)], load, row => refOf(row).Id, ct));
        return result;
    }

    private async Task<IReadOnlyList<T>> FindInRetainedVersionsAsync<T>(
        FeedSlug feed, IReadOnlyCollection<string> ids, VersionLoader<T> load, Func<T, string> idOf, CancellationToken ct)
    {
        if (await feeds.GetAsync(feed, ct) is not { } context) return [];
        var activations = await feeds.GetRetainedActivationsAsync(context, ct);
        var retained = activations
            .OrderByDescending(a => a.ActivatedAt)
            .ThenByDescending(a => a.VersionId.Value)
            .Select(a => a.VersionId)
            .Where(v => v != context.Feed.ActiveVersionId)
            .Distinct();
        var missing = new HashSet<string>(ids, StringComparer.Ordinal);
        var found = new List<T>();
        foreach (var version in retained)
        {
            if (missing.Count == 0) break;
            var rows = await load(version, [.. missing], ct);
            found.AddRange(rows);
            missing.ExceptWith(rows.Select(idOf));
        }
        return found;
    }

    private delegate Task<IReadOnlyList<T>> VersionLoader<T>(FeedVersionId version, IReadOnlyCollection<string> ids, CancellationToken ct);
}
