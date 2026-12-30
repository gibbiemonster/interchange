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
using Interchange.Domain.Schedule;

namespace Interchange.Api.GraphQL;

internal sealed class RouteByVersionDataLoader(IScheduleReadModel schedule, IBatchScheduler scheduler, DataLoaderOptions options)
    : ByVersionDataLoader<RouteRow>(scheduler, options)
{
    protected override Task<IReadOnlyList<RouteRow>> LoadVersionAsync(FeedVersionId version, IReadOnlyCollection<string> ids, CancellationToken ct) =>
        schedule.GetRoutesByVersionAsync(version, ids, ct);

    protected override string IdOf(RouteRow row) => row.RouteId;
}
