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
using Interchange.Application.Realtime;
using Interchange.Domain.Realtime;

namespace Interchange.Api.GraphQL;

internal sealed class AlertsDataLoader(AlertQueryHandler alerts, IBatchScheduler scheduler, DataLoaderOptions options)
    : BatchDataLoader<AlertTarget, RtAlert[]>(scheduler, options)
{
    protected override async Task<IReadOnlyDictionary<AlertTarget, RtAlert[]>> LoadBatchAsync(IReadOnlyList<AlertTarget> keys, CancellationToken ct)
    {
        var result = new Dictionary<AlertTarget, RtAlert[]>();
        foreach (var feed in keys.GroupBy(k => k.Feed))
        {
            var query = new AlertQuery(
                [.. feed.SelectMany(k => k.RouteIds).Distinct(StringComparer.Ordinal)],
                [.. feed.SelectMany(k => k.StopIds).Distinct(StringComparer.Ordinal)],
                [.. feed.SelectMany(k => k.TripIds).Distinct(StringComparer.Ordinal)],
                []);
            var found = await alerts.HandleAsync(feed.Key, query, ct);
            foreach (var key in feed)
                result[key] = [.. found.Where(a => a.Informs(key.RouteIds, key.StopIds, key.TripIds)).OrderBy(a => a.Id, StringComparer.Ordinal)];
        }
        return result;
    }
}
