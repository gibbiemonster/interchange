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
using Interchange.Application;
using Interchange.Application.Registry;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Domain.SharedKernel;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Registry;

internal sealed class FeedRepository(UnitOfWork session) : IFeedRepository
{
    public Task<Feed?> GetAsync(FeedId id, CancellationToken ct) =>
        session.ReadAsync((connection, transaction) => LoadAsync(connection, transaction, id.Value, ct), ct);

    public async Task<Feed?> GetBySlugAsync(FeedSlug slug, CancellationToken ct)
    {
        var id = await session.ReadAsync((connection, transaction) => connection.QuerySingleOrDefaultAsync<long?>(
            new CommandDefinition(Sql.Get("Registry.GetFeedIdBySlug"), new { slug = slug.Value }, transaction, cancellationToken: ct)), ct);
        return id is { } value ? await GetAsync(new FeedId(value), ct) : null;
    }

    public Task AddAsync(Feed feed, CancellationToken ct) =>
        session.WriteAsync(async (connection, transaction) =>
        {
            (long FeedId, long Xmin) inserted;
            try
            {
                inserted = await connection.QuerySingleAsync<(long FeedId, long Xmin)>(
                    new CommandDefinition(Sql.Get("Registry.InsertFeed"), Parameters(feed, expectedXmin: null), transaction, cancellationToken: ct));
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                throw new DomainException($"Choose another slug; a feed with slug '{feed.Slug}' exists.");
            }
            feed.AssignId(new FeedId(inserted.FeedId));
            ConcurrencyTokens.Record(feed, inserted.Xmin);
            await SyncRealtimeSourcesAsync(connection, transaction, feed, ct);
        }, ct);

    public Task SaveAsync(Feed feed, CancellationToken ct) =>
        session.WriteAsync(async (connection, transaction) =>
        {
            var expected = ConcurrencyTokens.Expected(feed);
            var current = await connection.QuerySingleOrDefaultAsync<long?>(
                new CommandDefinition(Sql.Get("Registry.LockFeed"), new { id = feed.Id.Value }, transaction, cancellationToken: ct));
            if (current is null)
                throw new ConcurrencyConflictException($"Check that feed '{feed.Slug}' ({feed.Id}) exists; it was deleted after it was loaded.");
            if (current != expected)
                throw new ConcurrencyConflictException($"Reload feed '{feed.Slug}' ({feed.Id}) and retry; someone else changed it after it was loaded.");

            var updated = await connection.QuerySingleOrDefaultAsync<long?>(
                new CommandDefinition(Sql.Get("Registry.UpdateFeed"), Parameters(feed, expected), transaction, cancellationToken: ct));
            if (updated is { } xmin) ConcurrencyTokens.Record(feed, xmin);
            await SyncRealtimeSourcesAsync(connection, transaction, feed, ct);
        }, ct);

    private static async Task<Feed?> LoadAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, long id, CancellationToken ct)
    {
        if (transaction is not null)
            await connection.ExecuteAsync(new CommandDefinition(Sql.Get("Registry.LockFeed"), new { id }, transaction, cancellationToken: ct));

        var row = await connection.QuerySingleOrDefaultAsync<FeedRow>(
            new CommandDefinition(Sql.Get("Registry.GetFeed"), new { id }, transaction, cancellationToken: ct));
        if (row is null) return null;

        var sources = await connection.QueryAsync<RealtimeSourceRow>(
            new CommandDefinition(Sql.Get("Registry.GetRealtimeSources"), new { id }, transaction, cancellationToken: ct));

        var feed = Feed.Rehydrate(
            new FeedId(row.FeedId),
            new OrgId(row.OrgId),
            FeedSlug.Create(row.Slug),
            row.Name,
            row.StaticUrl is null ? null : StaticSource.Create(row.StaticUrl),
            RefreshPolicies.FromDb(row.RefreshMode, row.RefreshIntervalSeconds),
            AgencyFilter.Of(row.AgencyFilter ?? []),
            QuirkSet.FromName(row.Quirks),
            FeedAuthJson.Deserialize(row.Auth),
            GateOverridesJson.Deserialize(row.ImportGateOverrides),
            TimeSpan.FromSeconds(row.StalenessThresholdSeconds),
            row.Enabled,
            row.ActiveVersionId is { } active ? new FeedVersionId(active) : null,
            sources.Select(s => RealtimeSource.Rehydrate(
                new RealtimeSourceId(s.SourceId), RealtimeKinds.FromDb(s.Kinds), new Uri(s.Url), TimeSpan.FromSeconds(s.PollSeconds), s.Enabled)));
        ConcurrencyTokens.Record(feed, row.Xmin);
        return feed;
    }

    private static async Task SyncRealtimeSourcesAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Feed feed, CancellationToken ct)
    {
        var keep = feed.RealtimeSources.Where(s => !s.Id.Equals(default(RealtimeSourceId))).Select(s => s.Id.Value).ToArray();
        await connection.ExecuteAsync(new CommandDefinition(
            Sql.Get("Registry.DeleteRemovedRealtimeSources"), new { FeedId = feed.Id.Value, Keep = keep }, transaction, cancellationToken: ct));

        foreach (var source in feed.RealtimeSources)
        {
            var parameters = new
            {
                FeedId = feed.Id.Value,
                SourceId = source.Id.Value,
                Kinds = RealtimeKinds.ToDb(source.Kinds),
                Url = source.Url.ToString(),
                PollSeconds = (int)source.PollInterval.TotalSeconds,
                source.Enabled,
            };
            if (source.Id.Equals(default(RealtimeSourceId)))
            {
                var id = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
                    Sql.Get("Registry.InsertRealtimeSource"), parameters, transaction, cancellationToken: ct));
                source.AssignId(new RealtimeSourceId(id));
            }
            else
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    Sql.Get("Registry.UpdateRealtimeSource"), parameters, transaction, cancellationToken: ct));
            }
        }
    }

    private static object Parameters(Feed feed, long? expectedXmin) => new
    {
        FeedId = feed.Id.Value,
        OrgId = feed.OrgId.Value,
        Slug = feed.Slug.Value,
        feed.Name,
        StaticUrl = feed.StaticSource?.Url.ToString(),
        RefreshMode = RefreshPolicies.ModeToDb(feed.RefreshPolicy.Mode),
        RefreshIntervalSeconds = feed.RefreshPolicy.Interval?.TotalSeconds,
        AgencyFilter = feed.AgencyFilter.IsEmpty ? null : feed.AgencyFilter.AgencyIds.ToArray(),
        Quirks = feed.Quirks?.Name,
        Auth = FeedAuthJson.Serialize(feed.Auth),
        ImportGateOverrides = GateOverridesJson.Serialize(feed.GateOverrides),
        StalenessThresholdSeconds = feed.StalenessThreshold.TotalSeconds,
        feed.Enabled,
        ActiveVersionId = feed.ActiveVersionId?.Value,
        ExpectedXmin = expectedXmin,
    };

    private sealed class FeedRow
    {
        public long FeedId { get; init; }
        public long OrgId { get; init; }
        public string Slug { get; init; } = "";
        public string Name { get; init; } = "";
        public string? StaticUrl { get; init; }
        public string RefreshMode { get; init; } = "manual";
        public double? RefreshIntervalSeconds { get; init; }
        public string[]? AgencyFilter { get; init; }
        public string? Quirks { get; init; }
        public string Auth { get; init; } = "{}";
        public string ImportGateOverrides { get; init; } = "{}";
        public double StalenessThresholdSeconds { get; init; }
        public bool Enabled { get; init; }
        public long? ActiveVersionId { get; init; }
        public long Xmin { get; init; }
    }

    private sealed class RealtimeSourceRow
    {
        public long SourceId { get; init; }
        public string[] Kinds { get; init; } = [];
        public string Url { get; init; } = "";
        public int PollSeconds { get; init; }
        public bool Enabled { get; init; }
    }
}
