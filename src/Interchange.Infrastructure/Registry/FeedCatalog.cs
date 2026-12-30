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
using Interchange.Application.Registry;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Registry;

internal sealed class FeedCatalog(NpgsqlDataSource dataSource) : IFeedCatalog
{
    private const int CommandTimeoutSeconds = 10;

    public async Task<IReadOnlyList<FeedSummaryRow>> ListFeedsAsync(CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var feeds = (await connection.QueryAsync<FeedRecord>(Command("Registry.ListFeeds", null, ct))).AsList();
        var sources = (await connection.QueryAsync<SourceRecord>(Command("Registry.ListEnabledRealtimeSources", null, ct)))
            .ToLookup(s => s.FeedId);

        return
        [
            .. feeds.Select(f => new FeedSummaryRow(
                new FeedId(f.FeedId),
                FeedSlug.Create(f.Slug),
                f.Name,
                new OrgId(f.OrgId),
                f.OrgSlug,
                f.Enabled,
                RefreshPolicies.ModeFromDb(f.RefreshMode),
                QuirkSet.FromName(f.Quirks),
                f.ActiveVersionId is { } v ? new FeedVersionId(v) : null,
                f.Timezone,
                DbTime.FromDb(f.ActivatedAt),
                DbTime.DateFromDb(f.ServiceStartDate),
                DbTime.DateFromDb(f.ServiceEndDate),
                TimeSpan.FromSeconds(f.StalenessSeconds),
                [.. sources[f.FeedId].Select(s => new RealtimeSourceSummary(
                    new RealtimeSourceId(s.SourceId), RealtimeKinds.FromDb(s.Kinds), TimeSpan.FromSeconds(s.PollSeconds)))],
                f.ActiveArchive)),
        ];
    }

    public async Task<IReadOnlyList<OrgRow>> ListOrgsAsync(CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var orgs = await connection.QueryAsync<OrgRecord>(Command("Registry.ListOrgs", null, ct));
        return [.. orgs.Select(o => new OrgRow(new OrgId(o.OrgId), o.Slug, o.Name, o.Region, o.Website, o.Attribution))];
    }

    public async Task<IReadOnlyList<VersionActivationRecord>> GetVersionActivationsAsync(FeedId feedId, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<ActivationRecord>(Command("Registry.GetVersionActivations", new { feedId = feedId.Value }, ct));
        return [.. rows.Select(r => new VersionActivationRecord(new FeedVersionId(r.VersionId), DbTime.FromDb(r.ActivatedAt)))];
    }

    private static CommandDefinition Command(string sqlName, object? args, CancellationToken ct) =>
        new(Sql.Get(sqlName), args, commandTimeout: CommandTimeoutSeconds, cancellationToken: ct);

    private sealed class FeedRecord
    {
        public long FeedId { get; init; }
        public string Slug { get; init; } = "";
        public string? Quirks { get; init; }
        public string Name { get; init; } = "";
        public long OrgId { get; init; }
        public string OrgSlug { get; init; } = "";
        public bool Enabled { get; init; }
        public string RefreshMode { get; init; } = "manual";
        public long? ActiveVersionId { get; init; }
        public string? Timezone { get; init; }
        public DateTime? ActivatedAt { get; init; }
        public DateTime? ServiceStartDate { get; init; }
        public DateTime? ServiceEndDate { get; init; }
        public double StalenessSeconds { get; init; }
        public string? ActiveArchive { get; init; }
    }

    private sealed class SourceRecord
    {
        public long SourceId { get; init; }
        public long FeedId { get; init; }
        public string[] Kinds { get; init; } = [];
        public int PollSeconds { get; init; }
    }

    private sealed class OrgRecord
    {
        public long OrgId { get; init; }
        public string Slug { get; init; } = "";
        public string Name { get; init; } = "";
        public string? Region { get; init; }
        public string? Website { get; init; }
        public string? Attribution { get; init; }
    }

    private sealed class ActivationRecord
    {
        public long VersionId { get; init; }
        public DateTime ActivatedAt { get; init; }
    }
}
