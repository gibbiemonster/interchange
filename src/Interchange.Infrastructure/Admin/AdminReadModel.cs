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

using Dapper;
using Npgsql;
using Interchange.Application.Admin;
using Interchange.Application.Registry;
using Interchange.Domain.Access;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Admin;

internal sealed class AdminReadModel(NpgsqlDataSource dataSource) : IAdminReadModel
{
    public async Task<IReadOnlyList<AdminFeedRow>> ListFeedsAsync(CancellationToken ct) =>
        [.. (await QueryAsync<FeedRecord>("Admin.ListFeeds", null, ct)).Select(r => new AdminFeedRow(
            new FeedId(r.FeedId), r.Slug, r.Name, r.OrgSlug, r.Enabled,
            RefreshPolicies.FromDb(r.RefreshMode, r.RefreshIntervalSeconds),
            TimeSpan.FromSeconds(r.StalenessSeconds),
            r.ActiveVersionId is { } v ? new FeedVersionId(v) : null,
            DbTime.DateFromDb(r.ServiceEndDate),
            DbTime.FromDb(r.LastRefreshedAt),
            r.LastOutcome is null ? null : FetchOutcomes.FromDb(r.LastOutcome),
            r.ConsecutiveFailures,
            r.LastError))];

    public Task<IReadOnlyList<AdminRealtimeSourceRow>> ListRealtimeSourcesAsync(CancellationToken ct) => RealtimeSourcesAsync(null, ct);

    public async Task<AdminFeedDetail?> GetFeedDetailAsync(FeedId feedId, CancellationToken ct)
    {
        if ((await QueryAsync<FeedDetailRecord>("Admin.GetFeedDetail", new { FeedId = feedId.Value }, ct)).SingleOrDefault() is not { } r) return null;
        return new AdminFeedDetail(
            feedId,
            FeedSlug.Create(r.Slug),
            r.Name,
            r.Xmin,
            r.StaticUrl is null ? null : StaticSource.Create(r.StaticUrl),
            RefreshPolicies.FromDb(r.RefreshMode, r.RefreshIntervalSeconds),
            r.Enabled,
            TimeSpan.FromSeconds(r.StalenessSeconds),
            AgencyFilter.Of(r.AgencyFilter ?? []),
            FeedAuthJson.Deserialize(r.Auth),
            GateOverridesJson.Deserialize(r.ImportGateOverrides),
            QuirkSet.FromName(r.Quirks),
            r.ActiveVersionId is { } active ? new FeedVersionId(active) : null,
            r.LastCheckedAt is { } checkedAt && r.LastOutcome is { } outcome
                ? new AdminFetchStatus(DbTime.FromDb(checkedAt), FetchOutcomes.FromDb(outcome), r.ConsecutiveFailures, r.LastError)
                : null,
            await RealtimeSourcesAsync(feedId, ct));
    }

    public async Task<AdminFeedVersions?> GetFeedVersionsAsync(FeedId feedId, CancellationToken ct)
    {
        var args = new { FeedId = feedId.Value };
        if ((await QueryAsync<string>("Admin.GetFeedSlug", args, ct)).SingleOrDefault() is not { } slug) return null;
        var versions = await QueryAsync<VersionRecord>("Admin.ListFeedVersions", args, ct);
        return new AdminFeedVersions(FeedSlug.Create(slug), [.. versions.Select(v => v.ToRow())]);
    }

    private async Task<IReadOnlyList<AdminRealtimeSourceRow>> RealtimeSourcesAsync(FeedId? feedId, CancellationToken ct) =>
        [.. (await QueryAsync<SourceRecord>("Admin.ListRealtimeSources", new { FeedId = feedId?.Value }, ct)).Select(r => new AdminRealtimeSourceRow(
            new FeedId(r.FeedId), new RealtimeSourceId(r.SourceId), RealtimeKinds.FromDb(r.Kinds), r.Url, r.Enabled, TimeSpan.FromSeconds(r.PollSeconds),
            DbTime.FromDb(r.LastSuccessAt), DbTime.FromDb(r.LastHeaderTimestamp), r.ConsecutiveFailures, r.LastError))];

    public async Task<IReadOnlyList<FeedSecretRow>> ListSecretsAsync(FeedId feedId, CancellationToken ct) =>
        [.. (await QueryAsync<SecretRecord>("Admin.ListSecrets", new { FeedId = feedId.Value }, ct))
            .Select(r => new FeedSecretRow(r.Name, DbTime.FromDb(r.UpdatedAt)))];

    public async Task<IReadOnlyList<VersionIssueCount>> CountIssuesAsync(FeedId feedId, CancellationToken ct) =>
        [.. (await QueryAsync<IssueCountRecord>("Admin.CountIssues", new { FeedId = feedId.Value }, ct))
            .Select(r => new VersionIssueCount(new FeedVersionId(r.VersionId), IssueSeverities.FromDb(r.Severity), r.Issues, r.Occurrences))];

    public async Task<IReadOnlyList<VersionIssueRow>> ListIssuesAsync(FeedVersionId versionId, CancellationToken ct) =>
        [.. (await QueryAsync<IssueRecord>("Admin.ListIssues", new { VersionId = versionId.Value }, ct))
            .Select(r => new VersionIssueRow(r.File, r.ColumnName, IssueSeverities.FromDb(r.Severity), r.Code, r.Message, r.Occurrences, r.FirstRow))];

    public async Task<IReadOnlyList<ApiClientListRow>> ListApiClientsAsync(CancellationToken ct) =>
        [.. (await QueryAsync<ClientRecord>("Admin.ListApiClients", null, ct))
            .Select(r => new ApiClientListRow(new ApiClientId(r.ClientId), r.Name, r.Enabled, DbTime.FromDb(r.CreatedAt)))];

    public async Task<IReadOnlyList<AuditEntry>> ListAuditAsync(AuditQuery query, CancellationToken ct) =>
        [.. (await QueryAsync<AuditRecord>("Admin.ListAudit", new { query.Entity, query.Actor, query.BeforeId, query.Limit }, ct))
            .Select(r => new AuditEntry(r.AuditId, DbTime.FromDb(r.At), r.Actor, r.Entity, r.EntityId, r.Action, r.Before, r.After))];

    private async Task<IEnumerable<T>> QueryAsync<T>(string sql, object? args, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        return await connection.QueryAsync<T>(new CommandDefinition(Sql.Get(sql), args, cancellationToken: ct));
    }

    private sealed class FeedRecord
    {
        public long FeedId { get; init; }
        public string Slug { get; init; } = "";
        public string Name { get; init; } = "";
        public string OrgSlug { get; init; } = "";
        public bool Enabled { get; init; }
        public string RefreshMode { get; init; } = "manual";
        public double? RefreshIntervalSeconds { get; init; }
        public double StalenessSeconds { get; init; }
        public long? ActiveVersionId { get; init; }
        public DateTime? ServiceEndDate { get; init; }
        public DateTime? LastRefreshedAt { get; init; }
        public string? LastOutcome { get; init; }
        public int ConsecutiveFailures { get; init; }
        public string? LastError { get; init; }
    }

    private sealed class FeedDetailRecord
    {
        public string Slug { get; init; } = "";
        public string Name { get; init; } = "";
        public string? StaticUrl { get; init; }
        public string RefreshMode { get; init; } = "manual";
        public double? RefreshIntervalSeconds { get; init; }
        public string[]? AgencyFilter { get; init; }
        public string? Quirks { get; init; }
        public string Auth { get; init; } = "{}";
        public string ImportGateOverrides { get; init; } = "{}";
        public double StalenessSeconds { get; init; }
        public bool Enabled { get; init; }
        public long? ActiveVersionId { get; init; }
        public long Xmin { get; init; }
        public DateTime? LastCheckedAt { get; init; }
        public string? LastOutcome { get; init; }
        public int ConsecutiveFailures { get; init; }
        public string? LastError { get; init; }
    }

    private sealed class VersionRecord
    {
        public long FeedVersionId { get; init; }
        public string Source { get; init; } = "";
        public string? SourceUrl { get; init; }
        public DateTime FetchedAt { get; init; }
        public DateTime? ActivatedAt { get; init; }
        public string Status { get; init; } = "";
        public string? Timezone { get; init; }
        public DateTime? FeedStartDate { get; init; }
        public DateTime? FeedEndDate { get; init; }
        public DateTime? ServiceStartDate { get; init; }
        public DateTime? ServiceEndDate { get; init; }
        public string Stats { get; init; } = "{}";
        public string? Error { get; init; }

        public AdminVersionRow ToRow()
        {
            var metadata = Timezone is null && FeedStartDate is null && FeedEndDate is null && ServiceStartDate is null && ServiceEndDate is null
                ? null
                : new VersionMetadata(Timezone, DbTime.DateFromDb(FeedStartDate), DbTime.DateFromDb(FeedEndDate),
                    DbTime.DateFromDb(ServiceStartDate), DbTime.DateFromDb(ServiceEndDate));
            return new AdminVersionRow(new FeedVersionId(FeedVersionId), VersionStatuses.FromDb(Status), ImportSources.FromDb(Source), SourceUrl,
                DbTime.FromDb(FetchedAt), DbTime.FromDb(ActivatedAt), metadata, StatsJson.Deserialize(Stats), Error);
        }
    }

    private sealed class SourceRecord
    {
        public long FeedId { get; init; }
        public long SourceId { get; init; }
        public string[] Kinds { get; init; } = [];
        public string Url { get; init; } = "";
        public bool Enabled { get; init; }
        public int PollSeconds { get; init; }
        public DateTime? LastSuccessAt { get; init; }
        public DateTime? LastHeaderTimestamp { get; init; }
        public int ConsecutiveFailures { get; init; }
        public string? LastError { get; init; }
    }

    private sealed class SecretRecord
    {
        public string Name { get; init; } = "";
        public DateTime UpdatedAt { get; init; }
    }

    private sealed class IssueCountRecord
    {
        public long VersionId { get; init; }
        public string Severity { get; init; } = "";
        public int Issues { get; init; }
        public long Occurrences { get; init; }
    }

    private sealed class IssueRecord
    {
        public string? File { get; init; }
        public string? ColumnName { get; init; }
        public string Severity { get; init; } = "";
        public string Code { get; init; } = "";
        public string Message { get; init; } = "";
        public int Occurrences { get; init; }
        public long? FirstRow { get; init; }
    }

    private sealed class ClientRecord
    {
        public long ClientId { get; init; }
        public string Name { get; init; } = "";
        public bool Enabled { get; init; }
        public DateTime CreatedAt { get; init; }
    }

    private sealed class AuditRecord
    {
        public long AuditId { get; init; }
        public DateTime At { get; init; }
        public string Actor { get; init; } = "";
        public string Entity { get; init; } = "";
        public string? EntityId { get; init; }
        public string Action { get; init; } = "";
        public string? Before { get; init; }
        public string? After { get; init; }
    }
}
