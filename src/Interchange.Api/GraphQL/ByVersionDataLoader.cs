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

using Interchange.Domain.Schedule;

namespace Interchange.Api.GraphQL;

internal abstract class ByVersionDataLoader<TRow>(IBatchScheduler scheduler, DataLoaderOptions options)
    : BatchDataLoader<VersionRef, TRow>(scheduler, options)
{
    protected abstract Task<IReadOnlyList<TRow>> LoadVersionAsync(FeedVersionId version, IReadOnlyCollection<string> ids, CancellationToken ct);

    protected abstract string IdOf(TRow row);

    protected override async Task<IReadOnlyDictionary<VersionRef, TRow>> LoadBatchAsync(IReadOnlyList<VersionRef> keys, CancellationToken ct)
    {
        var result = new Dictionary<VersionRef, TRow>();
        foreach (var version in keys.GroupBy(k => k.Version))
            foreach (var row in await LoadVersionAsync(version.Key, [.. version.Select(k => k.Id).Distinct(StringComparer.Ordinal)], ct))
                result[new VersionRef(version.Key, IdOf(row))] = row;
        return result;
    }
}
