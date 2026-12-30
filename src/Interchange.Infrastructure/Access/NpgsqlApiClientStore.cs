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
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Access;

internal sealed class NpgsqlApiClientStore(NpgsqlDataSource dataSource) : IApiClientStore
{
    public async Task<ApiClientRow?> FindByKeyHashAsync(string keySha256Hex, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(keySha256Hex);
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var row = await connection.QuerySingleOrDefaultAsync<ClientRecord>(
            new CommandDefinition(Sql.Get("Access.FindApiClientByKeyHash"), new { keyHash = keySha256Hex }, cancellationToken: ct));
        return row is null ? null : new ApiClientRow(new ApiClientId(row.ClientId), row.Name, row.Enabled);
    }

    private sealed class ClientRecord
    {
        public long ClientId { get; init; }
        public string Name { get; init; } = "";
        public bool Enabled { get; init; }
    }
}
