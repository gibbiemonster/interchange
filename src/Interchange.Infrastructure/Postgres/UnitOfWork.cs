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

namespace Interchange.Infrastructure.Postgres;

internal sealed class UnitOfWork(NpgsqlDataSource dataSource, ICurrentActor actor) : IUnitOfWork, IAsyncDisposable, IDisposable
{
    private NpgsqlConnection? _connection;
    private NpgsqlTransaction? _transaction;

    public bool IsActive => _transaction is not null;

    public async Task<IUnitOfWorkScope> BeginAsync(CancellationToken ct)
    {
        if (IsActive) throw new InvalidOperationException("Finish the active unit of work in this scope first; nesting is not supported.");
        var connection = await dataSource.OpenConnectionAsync(ct);
        try
        {
            var transaction = await connection.BeginTransactionAsync(ct);
            await SetActorAsync(connection, transaction, ct);
            _connection = connection;
            _transaction = transaction;
            return new Scope(this);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    internal async Task<T> ReadAsync<T>(Func<NpgsqlConnection, NpgsqlTransaction?, Task<T>> work, CancellationToken ct)
    {
        if (_transaction is not null) return await work(_connection!, _transaction);
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        return await work(connection, null);
    }

    internal async Task WriteAsync(Func<NpgsqlConnection, NpgsqlTransaction, Task> work, CancellationToken ct)
    {
        if (_transaction is not null)
        {
            await work(_connection!, _transaction);
            return;
        }
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await SetActorAsync(connection, transaction, ct);
        await work(connection, transaction);
        await transaction.CommitAsync(ct);
    }

    public async ValueTask DisposeAsync() => await EndAsync(commit: false, CancellationToken.None);

    public void Dispose()
    {
        var connection = _connection;
        var transaction = _transaction;
        _transaction = null;
        _connection = null;
        transaction?.Dispose();
        connection?.Dispose();
    }

    private async Task SetActorAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken ct) =>
        await connection.ExecuteScalarAsync<string>(new CommandDefinition(
            Sql.Get("Postgres.SetActor"), new { actor = actor.Actor }, transaction, cancellationToken: ct));

    private async Task EndAsync(bool commit, CancellationToken ct)
    {
        var connection = _connection;
        var transaction = _transaction;
        if (transaction is null) return;
        try
        {
            if (commit) await transaction.CommitAsync(ct);
        }
        finally
        {
            _transaction = null;
            _connection = null;
            await transaction.DisposeAsync();

            if (connection is not null) await connection.DisposeAsync();
        }
    }

    private sealed class Scope(UnitOfWork owner) : IUnitOfWorkScope
    {
        private bool _ended;

        public async Task CommitAsync(CancellationToken ct)
        {
            if (_ended) throw new InvalidOperationException("Start a new unit of work; this one has already ended.");
            _ended = true;
            await owner.EndAsync(commit: true, ct);
        }

        public async ValueTask DisposeAsync()
        {
            if (_ended) return;
            _ended = true;
            await owner.EndAsync(commit: false, CancellationToken.None);
        }
    }
}
