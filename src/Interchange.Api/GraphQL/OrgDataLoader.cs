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

using Interchange.Application.Registry;
using Interchange.Domain.Registry;

namespace Interchange.Api.GraphQL;

internal sealed class OrgDataLoader(IFeedCatalog catalog, IBatchScheduler scheduler, DataLoaderOptions options)
    : BatchDataLoader<OrgId, OrgRow>(scheduler, options)
{
    protected override async Task<IReadOnlyDictionary<OrgId, OrgRow>> LoadBatchAsync(IReadOnlyList<OrgId> keys, CancellationToken ct) =>
        (await catalog.ListOrgsAsync(ct)).Where(o => keys.Contains(o.OrgId)).ToDictionary(o => o.OrgId);
}
