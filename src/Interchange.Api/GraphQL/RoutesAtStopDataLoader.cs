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

internal sealed class RoutesAtStopDataLoader(IScheduleReadModel schedule, IBatchScheduler scheduler, DataLoaderOptions options)
    : BatchDataLoader<GtfsRef, RouteRow[]>(scheduler, options)
{
    protected override async Task<IReadOnlyDictionary<GtfsRef, RouteRow[]>> LoadBatchAsync(IReadOnlyList<GtfsRef> keys, CancellationToken ct)
    {
        var result = new Dictionary<GtfsRef, RouteRow[]>();
        foreach (var feed in keys.GroupBy(k => k.Feed))
        {
            var rows = (await schedule.GetRoutesAtStopsAsync(feed.Key, [.. feed.Select(k => k.Id).Distinct(StringComparer.Ordinal)], ct))
                .ToLookup(r => r.StopId, r => r.Route, StringComparer.Ordinal);
            foreach (var key in feed) result[key] = [.. rows[key.Id]];
        }
        return result;
    }
}
