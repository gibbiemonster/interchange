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

namespace Interchange.Application.Registry;

public sealed record RealtimeSourceSummary(RealtimeSourceId SourceId, RealtimeFeedKinds Kinds, TimeSpan PollInterval);

public sealed record FeedSummaryRow(
    FeedId FeedId,
    FeedSlug Slug,
    string Name,
    OrgId OrgId,
    string OrgSlug,
    bool Enabled,
    RefreshMode RefreshMode,
    QuirkSet? Quirks,
    FeedVersionId? ActiveVersionId,
    string? Timezone,
    DateTimeOffset? ActiveVersionActivatedAt,
    DateOnly? ServiceStartDate,
    DateOnly? ServiceEndDate,
    TimeSpan StalenessThreshold,
    IReadOnlyList<RealtimeSourceSummary> RealtimeSources,
    string? ActiveArchive = null);

public sealed record OrgRow(OrgId OrgId, string Slug, string Name, string? Region, string? Website, string? Attribution);

public interface IFeedCatalog
{
    Task<IReadOnlyList<FeedSummaryRow>> ListFeedsAsync(CancellationToken ct);

    Task<IReadOnlyList<OrgRow>> ListOrgsAsync(CancellationToken ct);

    Task<IReadOnlyList<VersionActivationRecord>> GetVersionActivationsAsync(FeedId feedId, CancellationToken ct);
}
