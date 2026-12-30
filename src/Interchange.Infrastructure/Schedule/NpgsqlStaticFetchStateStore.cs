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
using Interchange.Application.Schedule;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Schedule;

internal sealed class NpgsqlStaticFetchStateStore(NpgsqlDataSource dataSource) : IStaticFetchStateStore
{
    public async Task<StaticFetchState?> GetAsync(FeedId feedId, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var row = await connection.QuerySingleOrDefaultAsync<StateRow>(new CommandDefinition(
            Sql.Get("Schedule.GetFetchState"), new { FeedId = feedId.Value }, cancellationToken: ct));
        return row?.ToState();
    }

    public async Task RecordAsync(StaticFetchState state, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(state);
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(Sql.Get("Schedule.UpsertFetchState"), new
        {
            FeedId = state.FeedId.Value,
            state.ETag,
            state.LastModified,
            LastCheckedAt = DbTime.ToDb(state.LastCheckedAt),
            LastChangedAt = DbTime.ToDb(state.LastChangedAt),
            LastOutcome = FetchOutcomes.ToDb(state.LastOutcome),
            state.ConsecutiveFailures,
            state.LastError,
        }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<ScheduledStaticFeed>> ListScheduledAsync(CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<ScheduledRow>(new CommandDefinition(
            Sql.Get("Schedule.ListScheduledFeeds"), cancellationToken: ct));
        return [.. rows.Select(r => new ScheduledStaticFeed(
            new FeedId(r.FeedId),
            FeedSlug.Create(r.Slug),
            RefreshPolicy.Rehydrate(RefreshMode.Interval, TimeSpan.FromSeconds(r.RefreshIntervalSeconds)),
            r.HasState ? r.ToState() : null))];
    }

    private class StateRow
    {
        public long FeedId { get; init; }
        public string? ETag { get; init; }
        public string? LastModified { get; init; }
        public DateTime? LastCheckedAt { get; init; }
        public DateTime? LastChangedAt { get; init; }
        public string? LastOutcome { get; init; }
        public int ConsecutiveFailures { get; init; }
        public string? LastError { get; init; }

        public StaticFetchState ToState() => new(
            new FeedId(FeedId),
            ETag,
            LastModified,
            DbTime.FromDb(LastCheckedAt ?? throw new InvalidOperationException($"Set last_checked_at in the fetch state of feed {FeedId}.")),
            DbTime.FromDb(LastChangedAt),
            FetchOutcomes.FromDb(LastOutcome ?? throw new InvalidOperationException($"Set last_outcome in the fetch state of feed {FeedId}.")),
            ConsecutiveFailures,
            LastError);
    }

    private sealed class ScheduledRow : StateRow
    {
        public string Slug { get; init; } = "";
        public double RefreshIntervalSeconds { get; init; }
        public bool HasState { get; init; }
    }
}
