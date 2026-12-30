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
using Interchange.Application;
using Interchange.Application.Schedule;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Schedule;

internal sealed class FeedVersionRepository(UnitOfWork session) : IFeedVersionRepository
{
    public Task<FeedVersion?> GetAsync(FeedVersionId id, CancellationToken ct) =>
        session.ReadAsync(async (connection, transaction) =>
        {
            if (transaction is not null)
                await connection.ExecuteAsync(new CommandDefinition(Sql.Get("Schedule.LockFeedVersion"), new { id = id.Value }, transaction, cancellationToken: ct));
            var row = await connection.QuerySingleOrDefaultAsync<FeedVersionRow>(
                new CommandDefinition(Sql.Get("Schedule.GetFeedVersion"), new { id = id.Value }, transaction, cancellationToken: ct));
            return row?.ToFeedVersion();
        }, ct);

    public Task<IReadOnlyList<FeedVersion>> FindBySha256Async(FeedId feedId, ContentHash hash, CancellationToken ct) =>
        session.ReadAsync<IReadOnlyList<FeedVersion>>(async (connection, transaction) =>
        {
            var rows = await connection.QueryAsync<FeedVersionRow>(new CommandDefinition(
                Sql.Get("Schedule.FindFeedVersionsBySha256"), new { feedId = feedId.Value, sha256 = hash.Value }, transaction, cancellationToken: ct));
            return [.. rows.Select(r => r.ToFeedVersion())];
        }, ct);

    public Task<IReadOnlyList<FeedVersion>> ListByFeedAsync(FeedId feedId, CancellationToken ct) =>
        session.ReadAsync<IReadOnlyList<FeedVersion>>(async (connection, transaction) =>
        {
            var rows = await connection.QueryAsync<FeedVersionRow>(new CommandDefinition(
                Sql.Get("Schedule.ListFeedVersions"), new { feedId = feedId.Value }, transaction, cancellationToken: ct));
            return [.. rows.Select(r => r.ToFeedVersion())];
        }, ct);

    public Task<IReadOnlyList<FeedVersion>> FindLoadingAsync(FeedId feedId, CancellationToken ct) =>
        session.ReadAsync<IReadOnlyList<FeedVersion>>(async (connection, transaction) =>
        {
            var rows = await connection.QueryAsync<FeedVersionRow>(new CommandDefinition(
                Sql.Get("Schedule.FindLoadingFeedVersions"), new { feedId = feedId.Value }, transaction, cancellationToken: ct));
            return [.. rows.Select(r => r.ToFeedVersion())];
        }, ct);

    public Task AddAsync(FeedVersion version, CancellationToken ct) =>
        session.WriteAsync(async (connection, transaction) =>
        {
            var inserted = await connection.QuerySingleAsync<(long FeedVersionId, long Xmin)>(new CommandDefinition(
                Sql.Get("Schedule.InsertFeedVersion"), Parameters(version, expectedXmin: null), transaction, cancellationToken: ct));
            version.AssignId(new FeedVersionId(inserted.FeedVersionId));
            ConcurrencyTokens.Record(version, inserted.Xmin);
        }, ct);

    public Task SaveAsync(FeedVersion version, CancellationToken ct) =>
        session.WriteAsync(async (connection, transaction) =>
        {
            var updated = await connection.QuerySingleOrDefaultAsync<long?>(new CommandDefinition(
                Sql.Get("Schedule.UpdateFeedVersion"), Parameters(version, ConcurrencyTokens.Expected(version)), transaction, cancellationToken: ct));
            ConcurrencyTokens.Record(version, updated ?? throw new ConcurrencyConflictException(
                $"Reload feed version {version.Id} and retry; someone else changed or deleted it after it was loaded."));
        }, ct);

    private static object Parameters(FeedVersion v, long? expectedXmin) => new
    {
        FeedVersionId = v.Id.Value,
        FeedId = v.FeedId.Value,
        Sha256 = v.ContentHash.Value,
        Source = ImportSources.ToDb(v.Source),
        v.SourceUrl,
        FetchedAt = DbTime.ToDb(v.FetchedAt),
        ImportedAt = DbTime.ToDb(v.ImportedAt),
        ActivatedAt = DbTime.ToDb(v.ActivatedAt),
        Status = VersionStatuses.ToDb(v.Status),
        v.Metadata?.Timezone,
        FeedStartDate = DbTime.ToDb(v.Metadata?.FeedStartDate),
        FeedEndDate = DbTime.ToDb(v.Metadata?.FeedEndDate),
        ServiceStartDate = DbTime.ToDb(v.Metadata?.ServiceStartDate),
        ServiceEndDate = DbTime.ToDb(v.Metadata?.ServiceEndDate),
        Stats = StatsJson.Serialize(v.Stats),
        v.Error,
        ExpectedXmin = expectedXmin,
    };

    private sealed class FeedVersionRow
    {
        public long FeedVersionId { get; init; }
        public long FeedId { get; init; }
        public string Sha256 { get; init; } = "";
        public string Source { get; init; } = "";
        public string? SourceUrl { get; init; }
        public DateTime FetchedAt { get; init; }
        public DateTime? ImportedAt { get; init; }
        public DateTime? ActivatedAt { get; init; }
        public string Status { get; init; } = "";
        public string? Timezone { get; init; }
        public DateTime? FeedStartDate { get; init; }
        public DateTime? FeedEndDate { get; init; }
        public DateTime? ServiceStartDate { get; init; }
        public DateTime? ServiceEndDate { get; init; }
        public string Stats { get; init; } = "{}";
        public string? Error { get; init; }
        public long Xmin { get; init; }

        public FeedVersion ToFeedVersion()
        {
            var metadata = Timezone is null && FeedStartDate is null && FeedEndDate is null && ServiceStartDate is null && ServiceEndDate is null
                ? null
                : new VersionMetadata(Timezone, DbTime.DateFromDb(FeedStartDate), DbTime.DateFromDb(FeedEndDate),
                    DbTime.DateFromDb(ServiceStartDate), DbTime.DateFromDb(ServiceEndDate));
            var version = FeedVersion.Rehydrate(
                new FeedVersionId(FeedVersionId),
                new FeedId(FeedId),
                ContentHash.Parse(Sha256),
                ImportSources.FromDb(Source),
                SourceUrl,
                DbTime.FromDb(FetchedAt),
                DbTime.FromDb(ImportedAt),
                DbTime.FromDb(ActivatedAt),
                VersionStatuses.FromDb(Status),
                metadata,
                StatsJson.Deserialize(Stats),
                Error);
            ConcurrencyTokens.Record(version, Xmin);
            return version;
        }
    }
}
