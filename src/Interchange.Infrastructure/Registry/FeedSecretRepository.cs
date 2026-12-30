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
using Interchange.Application.Registry;
using Interchange.Domain.Registry;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Registry;

internal sealed class FeedSecretRepository(UnitOfWork session) : IFeedSecretRepository
{
    public Task SetAsync(FeedId feedId, FeedSecret secret, CancellationToken ct) =>
        session.WriteAsync((connection, transaction) => connection.ExecuteAsync(new CommandDefinition(
            Sql.Get("Registry.UpsertFeedSecret"), new { FeedId = feedId.Value, secret.Name, secret.Value }, transaction, cancellationToken: ct)), ct);

    public Task DeleteAsync(FeedId feedId, string name, CancellationToken ct) =>
        session.WriteAsync((connection, transaction) => connection.ExecuteAsync(new CommandDefinition(
            Sql.Get("Registry.DeleteFeedSecret"), new { FeedId = feedId.Value, Name = name }, transaction, cancellationToken: ct)), ct);
}
