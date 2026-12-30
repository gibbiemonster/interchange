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
using Interchange.Application.Access;
using Interchange.Domain.Access;
using Interchange.Domain.SharedKernel;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Access;

internal sealed class ApiClientRepository(UnitOfWork session) : IApiClientRepository
{
    public Task<ApiClient?> GetAsync(ApiClientId id, CancellationToken ct) =>
        session.ReadAsync(async (connection, transaction) =>
        {
            var row = await connection.QuerySingleOrDefaultAsync<ClientRow>(new CommandDefinition(
                Sql.Get("Access.GetApiClient"), new { Id = id.Value }, transaction, cancellationToken: ct));
            return row is null ? null : ApiClient.Rehydrate(new ApiClientId(row.ClientId), row.Name, row.KeyHash, row.Enabled);
        }, ct);

    public Task AddAsync(ApiClient client, CancellationToken ct) =>
        session.WriteAsync(async (connection, transaction) =>
        {
            try
            {
                var id = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
                    Sql.Get("Access.InsertApiClient"), new { client.Name, client.KeyHash, client.Enabled }, transaction, cancellationToken: ct));
                client.AssignId(new ApiClientId(id));
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                throw new DomainException($"Choose another name; an API client named '{client.Name}' exists.");
            }
        }, ct);

    public Task SaveAsync(ApiClient client, CancellationToken ct) =>
        session.WriteAsync((connection, transaction) => connection.ExecuteAsync(new CommandDefinition(
            Sql.Get("Access.UpdateApiClient"), new { Id = client.Id.Value, client.Enabled }, transaction, cancellationToken: ct)), ct);

    public Task DeleteAsync(ApiClientId id, CancellationToken ct) =>
        session.WriteAsync((connection, transaction) => connection.ExecuteAsync(new CommandDefinition(
            Sql.Get("Access.DeleteApiClient"), new { Id = id.Value }, transaction, cancellationToken: ct)), ct);

    private sealed class ClientRow
    {
        public long ClientId { get; init; }
        public string Name { get; init; } = "";
        public string KeyHash { get; init; } = "";
        public bool Enabled { get; init; }
    }
}
