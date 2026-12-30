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

using System.Globalization;
using System.Runtime.CompilerServices;
using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using Interchange.Application.Schedule;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Schedule;

internal sealed class NpgsqlStaticImportQueue(NpgsqlDataSource dataSource, ILogger<NpgsqlStaticImportQueue> logger) : IStaticImportQueue
{
    public const string Channel = "static_import_requested";

    public async Task EnqueueAsync(StaticImportRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var id = await connection.ExecuteScalarAsync<long>(new CommandDefinition(Sql.Get("Schedule.EnqueueStaticImport"), new
        {
            FeedId = request.FeedId.Value,
            Kind = StaticImportKinds.ToDb(request.Kind),
            ArchiveSha256 = request.Archive?.Value,
            request.RequestedBy,
            RequestedAt = DbTime.ToDb(request.RequestedAt),
        }, cancellationToken: ct));
        request.AssignId(new StaticImportRequestId(id));
    }

    public async Task<IReadOnlyList<PendingStaticImport>> ListPendingAsync(CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<RequestRow>(new CommandDefinition(
            Sql.Get("Schedule.ListPendingStaticImports"), cancellationToken: ct));
        return [.. rows.Select(r => new PendingStaticImport(FeedSlug.Create(r.Slug), r.ToRequest()))];
    }

    public async Task RemoveAsync(StaticImportRequestId id, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(
            Sql.Get("Schedule.DeleteStaticImport"), new { RequestId = id.Value }, cancellationToken: ct));
    }

    public async IAsyncEnumerable<FeedId> ListenAsync([EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var payload in PostgresNotifications.ListenAsync(dataSource, Channel, logger, ct).ConfigureAwait(false))
        {
            if (long.TryParse(payload, NumberStyles.None, CultureInfo.InvariantCulture, out var feedId)) yield return new FeedId(feedId);
            else logger.LogWarning("Ignore {Channel} notification with invalid feed id payload", Channel);
        }
    }

    private sealed class RequestRow
    {
        public long RequestId { get; init; }
        public long FeedId { get; init; }
        public string Slug { get; init; } = "";
        public string Kind { get; init; } = "";
        public string? ArchiveSha256 { get; init; }
        public string RequestedBy { get; init; } = "";
        public DateTime RequestedAt { get; init; }

        public StaticImportRequest ToRequest() => StaticImportRequest.Rehydrate(
            new StaticImportRequestId(RequestId),
            new FeedId(FeedId),
            StaticImportKinds.FromDb(Kind),
            ArchiveSha256 is null ? null : ContentHash.Parse(ArchiveSha256),
            RequestedBy,
            DbTime.FromDb(RequestedAt));
    }
}
