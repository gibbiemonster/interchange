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
using Interchange.Domain.Schedule.Import;

namespace Interchange.Application.Schedule;

public interface IScheduleStore
{
    Task CreatePartitionsAsync(FeedVersionId versionId, CancellationToken ct);

    Task DropPartitionsAsync(FeedVersionId versionId, CancellationToken ct);

    Task<IReadOnlyList<string?>> ReadAgencyIdsAsync(FeedVersionId versionId, CancellationToken ct);

    Task RetainAgenciesAsync(FeedVersionId versionId, AgencySelection selection, CancellationToken ct);

    Task<IReadOnlyList<OrphanRemoval>> DeleteOrphansAsync(FeedVersionId versionId, IReadOnlyList<ReferenceRule> rules, CancellationToken ct);

    /// <summary>Tells the database what a newly loaded version holds, so that what's built from it next is planned well.</summary>
    Task AnalyzeAsync(FeedVersionId versionId, CancellationToken ct);

    Task BuildShapeLinesAsync(FeedVersionId versionId, CancellationToken ct);

    /// <summary>Works out where each trip starts and ends, which routes call at each stop and what riders can search for.</summary>
    Task BuildStopIndexesAsync(FeedVersionId versionId, CancellationToken ct);

    Task<ScheduleFacts> ReadScheduleFactsAsync(FeedVersionId versionId, CancellationToken ct);

    Task<ScheduleCounts> ReadCountsAsync(FeedVersionId versionId, CancellationToken ct);
}

public sealed record ScheduleCounts(IReadOnlyDictionary<string, long> RowCounts, long TripsWithFewerThanTwoStopTimes);
