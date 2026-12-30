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
using Interchange.Domain.Access;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Import;

namespace Interchange.Application.Admin;

public sealed record AdminFeedRow(
    FeedId FeedId,
    string Slug,
    string Name,
    string OrgSlug,
    bool Enabled,
    RefreshPolicy RefreshPolicy,
    TimeSpan StalenessThreshold,
    FeedVersionId? ActiveVersionId,
    DateOnly? ServiceEndDate,
    DateTimeOffset? LastRefreshedAt,
    StaticFetchOutcome? LastOutcome,
    int ConsecutiveFailures,
    string? LastError);

public sealed record AdminRealtimeSourceRow(
    FeedId FeedId,
    RealtimeSourceId SourceId,
    RealtimeFeedKinds Kinds,
    string Url,
    bool Enabled,
    TimeSpan PollInterval,
    DateTimeOffset? LastSuccessAt,
    DateTimeOffset? LastHeaderTimestamp,
    int ConsecutiveFailures,
    string? LastError);

public sealed record AdminFeedDetail(
    FeedId FeedId,
    FeedSlug Slug,
    string Name,
    long Version,
    StaticSource? StaticSource,
    RefreshPolicy RefreshPolicy,
    bool Enabled,
    TimeSpan StalenessThreshold,
    AgencyFilter AgencyFilter,
    FeedAuth Auth,
    ImportGateOverrides GateOverrides,
    QuirkSet? Quirks,
    FeedVersionId? ActiveVersionId,
    AdminFetchStatus? FetchStatus,
    IReadOnlyList<AdminRealtimeSourceRow> RealtimeSources);

public sealed record AdminFetchStatus(DateTimeOffset LastCheckedAt, StaticFetchOutcome LastOutcome, int ConsecutiveFailures, string? LastError);

public sealed record AdminFeedVersions(FeedSlug Slug, IReadOnlyList<AdminVersionRow> Versions);

public sealed record AdminVersionRow(
    FeedVersionId Id,
    FeedVersionStatus Status,
    ImportSource Source,
    string? SourceUrl,
    DateTimeOffset FetchedAt,
    DateTimeOffset? ActivatedAt,
    VersionMetadata? Metadata,
    VersionStats? Stats,
    string? Error);

public sealed record FeedSecretRow(string Name, DateTimeOffset UpdatedAt);

public sealed record VersionIssueCount(FeedVersionId VersionId, IssueSeverity Severity, int Issues, long Occurrences);

public sealed record VersionIssueRow(string? File, string? Column, IssueSeverity Severity, string Code, string Message, int Occurrences, long? FirstRow);

public sealed record ApiClientListRow(ApiClientId Id, string Name, bool Enabled, DateTimeOffset CreatedAt);

public sealed record AuditEntry(long AuditId, DateTimeOffset At, string Actor, string Entity, string? EntityId, string Action, string? Before, string? After);

public sealed record AuditQuery(string? Entity, string? Actor, long? BeforeId, int Limit);

public interface IAdminReadModel
{
    Task<IReadOnlyList<AdminFeedRow>> ListFeedsAsync(CancellationToken ct);

    Task<IReadOnlyList<AdminRealtimeSourceRow>> ListRealtimeSourcesAsync(CancellationToken ct);

    Task<AdminFeedDetail?> GetFeedDetailAsync(FeedId feedId, CancellationToken ct);

    Task<AdminFeedVersions?> GetFeedVersionsAsync(FeedId feedId, CancellationToken ct);

    Task<IReadOnlyList<FeedSecretRow>> ListSecretsAsync(FeedId feedId, CancellationToken ct);

    Task<IReadOnlyList<VersionIssueCount>> CountIssuesAsync(FeedId feedId, CancellationToken ct);

    Task<IReadOnlyList<VersionIssueRow>> ListIssuesAsync(FeedVersionId versionId, CancellationToken ct);

    Task<IReadOnlyList<ApiClientListRow>> ListApiClientsAsync(CancellationToken ct);

    Task<IReadOnlyList<AuditEntry>> ListAuditAsync(AuditQuery query, CancellationToken ct);
}
