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
using Microsoft.Extensions.Logging;
using Npgsql;
using Interchange.Application.Schedule;
using Interchange.Domain.Registry;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Schedule;

internal sealed class NpgsqlFeedImportLock(NpgsqlDataSource dataSource, ILogger<NpgsqlFeedImportLock> logger) : IFeedImportLock
{
    public const int Space = 0x5453494C;

    public async Task<IAsyncDisposable?> TryAcquireAsync(FeedId feedId, CancellationToken ct)
    {
        var args = new { Space, Key = KeyOf(feedId) };
        var connection = await dataSource.OpenConnectionAsync(ct);
        try
        {
            var acquired = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
                Sql.Get("Schedule.TryLockFeedImport"), args, cancellationToken: ct));
            if (acquired) return new Held(connection, args, feedId, logger);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
        await connection.DisposeAsync();
        return null;
    }

    internal static int KeyOf(FeedId feedId) => unchecked((int)(feedId.Value ^ (feedId.Value >> 32)));

    private sealed class Held(NpgsqlConnection connection, object args, FeedId feedId, ILogger logger) : IAsyncDisposable
    {
        private int _released;

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _released, 1) != 0) return;
            try
            {
                await connection.ExecuteScalarAsync<bool>(new CommandDefinition(Sql.Get("Schedule.UnlockFeedImport"), args));
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Check the static import lock of feed {FeedId}; it could not be released explicitly", feedId);
            }
            finally
            {
                await connection.DisposeAsync();
            }
        }
    }
}
