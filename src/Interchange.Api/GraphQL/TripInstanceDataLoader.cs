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

internal sealed class TripInstanceDataLoader(TripInstanceHandler trips, IBatchScheduler scheduler, DataLoaderOptions options)
    : BatchDataLoader<TripInstanceQuery, TripInstanceView>(scheduler, options)
{
    protected override async Task<IReadOnlyDictionary<TripInstanceQuery, TripInstanceView>> LoadBatchAsync(
        IReadOnlyList<TripInstanceQuery> keys, CancellationToken ct)
    {
        var result = new Dictionary<TripInstanceQuery, TripInstanceView>();
        foreach (var key in keys)
            if (await trips.HandleAsync(key, ct) is { } view) result[key] = view;
        return result;
    }
}
