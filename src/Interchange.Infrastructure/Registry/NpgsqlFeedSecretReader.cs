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
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Registry;

internal sealed class NpgsqlFeedSecretReader(NpgsqlDataSource dataSource) : IFeedSecretReader
{
    public async Task<string?> GetAsync(FeedId feedId, string secretName, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretName);
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            Sql.Get("Registry.GetFeedSecret"), new { FeedId = feedId.Value, Name = secretName }, cancellationToken: ct));
    }
}
