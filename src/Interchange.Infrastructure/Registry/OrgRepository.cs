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
using Interchange.Domain.SharedKernel;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Registry;

internal sealed class OrgRepository(UnitOfWork session) : IOrgRepository
{
    public Task<Org?> GetAsync(OrgId id, CancellationToken ct) =>
        session.ReadAsync(async (connection, transaction) =>
        {
            if (transaction is not null)
                await connection.ExecuteAsync(new CommandDefinition(Sql.Get("Registry.LockOrg"), new { id = id.Value }, transaction, cancellationToken: ct));
            var row = await connection.QuerySingleOrDefaultAsync<OrgRow>(
                new CommandDefinition(Sql.Get("Registry.GetOrg"), new { id = id.Value }, transaction, cancellationToken: ct));
            return row?.ToOrg();
        }, ct);

    public async Task<Org?> GetBySlugAsync(string slug, CancellationToken ct)
    {
        var id = await session.ReadAsync((connection, transaction) => connection.QuerySingleOrDefaultAsync<long?>(
            new CommandDefinition(Sql.Get("Registry.GetOrgIdBySlug"), new { slug }, transaction, cancellationToken: ct)), ct);
        return id is { } value ? await GetAsync(new OrgId(value), ct) : null;
    }

    public Task AddAsync(Org org, CancellationToken ct) =>
        session.WriteAsync(async (connection, transaction) =>
        {
            try
            {
                var id = await connection.ExecuteScalarAsync<long>(
                    new CommandDefinition(Sql.Get("Registry.InsertOrg"), Parameters(org), transaction, cancellationToken: ct));
                org.AssignId(new OrgId(id));
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                throw new DomainException($"Choose another slug; an org with slug '{org.Slug}' exists.");
            }
        }, ct);

    public Task SaveAsync(Org org, CancellationToken ct) =>
        session.WriteAsync((connection, transaction) => connection.ExecuteAsync(
            new CommandDefinition(Sql.Get("Registry.UpdateOrg"), Parameters(org), transaction, cancellationToken: ct)), ct);

    private static object Parameters(Org org) => new
    {
        OrgId = org.Id.Value,
        org.Slug,
        org.Name,
        org.Region,
        org.Website,
        org.Attribution,
    };

    private sealed class OrgRow
    {
        public long OrgId { get; init; }
        public string Slug { get; init; } = "";
        public string Name { get; init; } = "";
        public string? Region { get; init; }
        public string? Website { get; init; }
        public string? Attribution { get; init; }

        public Org ToOrg() => Org.Rehydrate(new OrgId(OrgId), Slug, Name, Region, Website, Attribution);
    }
}
