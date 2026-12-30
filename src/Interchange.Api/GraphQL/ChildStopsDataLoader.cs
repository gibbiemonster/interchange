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

internal sealed class ChildStopsDataLoader(IScheduleReadModel schedule, IBatchScheduler scheduler, DataLoaderOptions options)
    : BatchDataLoader<GtfsRef, StopRow[]>(scheduler, options)
{
    protected override async Task<IReadOnlyDictionary<GtfsRef, StopRow[]>> LoadBatchAsync(IReadOnlyList<GtfsRef> keys, CancellationToken ct)
    {
        var children = (await schedule.GetChildStopsAsync(keys, ct))
            .Where(c => c.ParentStation is not null)
            .ToLookup(c => new GtfsRef(c.Feed, c.ParentStation!));
        return keys.ToDictionary(k => k, k => children[k].ToArray());
    }
}
