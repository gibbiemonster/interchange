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
using Interchange.Application.Realtime;
using Interchange.Domain.Registry;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Realtime;

internal sealed class NpgsqlRealtimePollLog(NpgsqlDataSource dataSource) : IRealtimePollLog
{
    public async Task<IReadOnlyList<RealtimePollStatus>> GetAsync(FeedId feedId, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<Row>(new CommandDefinition(
            Sql.Get("Realtime.GetPollStatus"), new { FeedId = feedId.Value }, cancellationToken: ct));
        return [.. rows.Select(r => new RealtimePollStatus(
            new RealtimeSourceId(r.SourceId),
            new FeedId(r.FeedId),
            DbTime.FromDb(r.LastAttemptAt),
            DbTime.FromDb(r.LastSuccessAt),
            DbTime.FromDb(r.LastHeaderTimestamp),
            r.LastEntityCount,
            r.ConsecutiveFailures,
            r.LastError))];
    }

    public async Task RecordAsync(IReadOnlyCollection<RealtimePollStatus> statuses, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(statuses);
        if (statuses.Count == 0) return;
        var args = new
        {
            SourceIds = statuses.Select(s => s.SourceId.Value).ToArray(),
            LastAttemptAt = statuses.Select(s => DbTime.ToDb(s.LastAttemptAt)).ToArray(),
            LastSuccessAt = statuses.Select(s => DbTime.ToDb(s.LastSuccessAt)).ToArray(),
            LastHeaderTimestamp = statuses.Select(s => DbTime.ToDb(s.LastHeaderTimestamp)).ToArray(),
            LastEntityCount = statuses.Select(s => s.LastEntityCount).ToArray(),
            ConsecutiveFailures = statuses.Select(s => s.ConsecutiveFailures).ToArray(),
            LastError = statuses.Select(s => s.LastError).ToArray(),
        };
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(Sql.Get("Realtime.UpsertPollStatus"), args, cancellationToken: ct));
    }

    private sealed class Row
    {
        public long SourceId { get; init; }
        public long FeedId { get; init; }
        public DateTime LastAttemptAt { get; init; }
        public DateTime? LastSuccessAt { get; init; }
        public DateTime? LastHeaderTimestamp { get; init; }
        public int? LastEntityCount { get; init; }
        public int ConsecutiveFailures { get; init; }
        public string? LastError { get; init; }
    }
}
