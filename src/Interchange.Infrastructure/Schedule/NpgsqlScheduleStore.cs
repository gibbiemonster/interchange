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

using System.Text.Json;
using Dapper;
using Npgsql;
using Interchange.Application.Schedule;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Import;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Schedule;

internal sealed class NpgsqlScheduleStore(NpgsqlDataSource dataSource, IGtfsSpecProvider specProvider) : IScheduleStore
{
    private const int BulkCommandTimeoutSeconds = 0;

    internal static IReadOnlyDictionary<string, OrphanExecutor> OrphanExecutors { get; } = new Dictionary<string, OrphanExecutor>(StringComparer.Ordinal)
    {
        [ReferenceIntegrityPolicy.TripsWithoutRoute] = new("Schedule.References.TripsWithoutRoute", ["stop_times", "frequencies"]),
        [ReferenceIntegrityPolicy.StopTimesWithoutTrip] = new("Schedule.References.StopTimesWithoutTrip", []),
        [ReferenceIntegrityPolicy.StopTimesWithoutStop] = new("Schedule.References.StopTimesWithoutStop", []),
        [ReferenceIntegrityPolicy.FrequenciesWithoutTrip] = new("Schedule.References.FrequenciesWithoutTrip", []),
    };

    public async Task CreatePartitionsAsync(FeedVersionId versionId, CancellationToken ct)
    {
        using var activity = ImportTelemetry.StartStep("create_partitions", versionId.Value);
        await ExecuteAsync("Schedule.CreateVersionPartitions", versionId, ct);
    }

    public async Task DropPartitionsAsync(FeedVersionId versionId, CancellationToken ct)
    {
        using var activity = ImportTelemetry.StartStep("drop_partitions", versionId.Value);
        await ExecuteAsync("Schedule.DropVersionPartitions", versionId, ct);
    }

    public async Task<IReadOnlyList<string?>> ReadAgencyIdsAsync(FeedVersionId versionId, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var ids = await connection.QueryAsync<string?>(new CommandDefinition(
            Sql.Get("Schedule.ReadAgencyIds"), new { version = versionId.Value }, cancellationToken: ct));
        return [.. ids];
    }

    public async Task RetainAgenciesAsync(FeedVersionId versionId, AgencySelection selection, CancellationToken ct)
    {
        if (selection.KeepsAll) return;
        using var activity = ImportTelemetry.StartStep("agency_filter", versionId.Value);
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var removed = await connection.QuerySingleAsync<AgencyFilterResult>(new CommandDefinition(
            Sql.Get("Schedule.RetainAgencies"),
            new { version = versionId.Value, agencies = selection.AgencyIds.ToArray(), keepUnassigned = selection.KeepsUnassigned },
            transaction, BulkCommandTimeoutSeconds, cancellationToken: ct));
        await transaction.CommitAsync(ct);

        activity?.SetTag("interchange.removed.agencies", removed.Agencies);
        activity?.SetTag("interchange.removed.routes", removed.Routes);
        activity?.SetTag("interchange.removed.trips", removed.Trips);
        activity?.SetTag("interchange.removed.stop_times", removed.StopTimes);
    }

    public async Task<IReadOnlyList<OrphanRemoval>> DeleteOrphansAsync(FeedVersionId versionId, IReadOnlyList<ReferenceRule> rules, CancellationToken ct)
    {
        using var activity = ImportTelemetry.StartStep("reference_checks", versionId.Value);
        var executors = rules.Select(ExecutorFor).ToArray();

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var removals = new List<OrphanRemoval>(rules.Count);
        for (var i = 0; i < rules.Count; i++)
        {
            var (rule, executor) = (rules[i], executors[i]);
            var result = await connection.QuerySingleAsync<OrphanResult>(new CommandDefinition(
                Sql.Get(executor.SqlName), new { version = versionId.Value }, transaction, BulkCommandTimeoutSeconds, cancellationToken: ct));
            var dependants = result.Dependants is null
                ? new Dictionary<string, long>(StringComparer.Ordinal)
                : JsonSerializer.Deserialize<Dictionary<string, long>>(result.Dependants)!;
            if (!dependants.Keys.Order(StringComparer.Ordinal).SequenceEqual(rule.CascadedTables.Order(StringComparer.Ordinal)))
                throw new InvalidOperationException(
                    $"Align {executor.SqlName}: it reported dependants [{string.Join(", ", dependants.Keys)}], but rule '{rule.Key}' cascades to [{string.Join(", ", rule.CascadedTables)}].");
            removals.Add(new OrphanRemoval(rule.Key, result.Count, result.SampleValue, dependants));
        }
        await transaction.CommitAsync(ct);
        activity?.SetTag("interchange.reference_violations", removals.Count(r => r.Count > 0));
        return removals;
    }

    internal static OrphanExecutor ExecutorFor(ReferenceRule rule)
    {
        if (!OrphanExecutors.TryGetValue(rule.Key, out var executor))
            throw new InvalidOperationException($"Add an SQL executor for reference rule '{rule.Key}'.");
        if (!executor.CascadedTables.SequenceEqual(rule.CascadedTables, StringComparer.Ordinal))
            throw new InvalidOperationException(
                $"Align executor {executor.SqlName}: it cascades to [{string.Join(", ", executor.CascadedTables)}], but rule '{rule.Key}' declares [{string.Join(", ", rule.CascadedTables)}].");
        return executor;
    }

    public async Task AnalyzeAsync(FeedVersionId versionId, CancellationToken ct)
    {
        using var activity = ImportTelemetry.StartStep("analyze", versionId.Value);
        await ExecuteAsync("Schedule.AnalyzeVersion", versionId, ct);
    }

    public async Task BuildShapeLinesAsync(FeedVersionId versionId, CancellationToken ct)
    {
        using var activity = ImportTelemetry.StartStep("shape_lines", versionId.Value);
        await ExecuteAsync("Schedule.BuildShapeLines", versionId, ct);
    }

    public async Task BuildStopIndexesAsync(FeedVersionId versionId, CancellationToken ct)
    {
        using var activity = ImportTelemetry.StartStep("stop_indexes", versionId.Value);
        await ExecuteAsync("Schedule.BuildStopIndexes", versionId, ct);
    }

    public async Task<ScheduleFacts> ReadScheduleFactsAsync(FeedVersionId versionId, CancellationToken ct)
    {
        using var activity = ImportTelemetry.StartStep("read_metadata", versionId.Value);
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var results = await connection.QueryMultipleAsync(new CommandDefinition(
            Sql.Get("Schedule.ReadScheduleFacts"), new { version = versionId.Value }, commandTimeout: BulkCommandTimeoutSeconds, cancellationToken: ct));
        var timezones = (await results.ReadAsync<string>()).ToArray();
        var someLack = await results.ReadSingleAsync<bool>();
        var feedInfo = (await results.ReadAsync<FeedInfoRow>())
            .Select(r => new FeedInfoDates(DbTime.DateFromDb(r.StartDate), DbTime.DateFromDb(r.EndDate)))
            .ToArray();
        var calendar = await results.ReadSingleAsync<CalendarRow>();
        return new ScheduleFacts(timezones, someLack, feedInfo,
            DbTime.DateFromDb(calendar.CalendarStart), DbTime.DateFromDb(calendar.CalendarEnd),
            DbTime.DateFromDb(calendar.AddedDatesStart), DbTime.DateFromDb(calendar.AddedDatesEnd));
    }

    public async Task<ScheduleCounts> ReadCountsAsync(FeedVersionId versionId, CancellationToken ct)
    {
        using var activity = ImportTelemetry.StartStep("read_counts", versionId.Value);
        var tables = specProvider.Spec.Files
            .SelectMany(f => f.DbOnlyTables.Prepend(f.Table))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var counts = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var table in tables)
        {
            var sql = SqlTemplate.Render("Schedule.Bulk.CountRows", ("table", SqlTemplate.Identifier(table)));
            counts[table] = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
                sql, new { version = versionId.Value }, commandTimeout: BulkCommandTimeoutSeconds, cancellationToken: ct));
        }
        var shortTrips = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            Sql.Get("Schedule.CountTripsWithFewerThanTwoStopTimes"), new { version = versionId.Value },
            commandTimeout: BulkCommandTimeoutSeconds, cancellationToken: ct));
        return new ScheduleCounts(counts, shortTrips);
    }

    private async Task ExecuteAsync(string sqlName, FeedVersionId versionId, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(
            Sql.Get(sqlName), new { version = versionId.Value }, commandTimeout: BulkCommandTimeoutSeconds, cancellationToken: ct));
    }

    private sealed class AgencyFilterResult
    {
        public long Agencies { get; init; }
        public long Routes { get; init; }
        public long Trips { get; init; }
        public long StopTimes { get; init; }
        public long Frequencies { get; init; }
    }

    private sealed class OrphanResult
    {
        public long Count { get; init; }
        public string? SampleValue { get; init; }

        public string? Dependants { get; init; }
    }

    private sealed class FeedInfoRow
    {
        public DateTime? StartDate { get; init; }
        public DateTime? EndDate { get; init; }
    }

    private sealed class CalendarRow
    {
        public DateTime? CalendarStart { get; init; }
        public DateTime? CalendarEnd { get; init; }
        public DateTime? AddedDatesStart { get; init; }
        public DateTime? AddedDatesEnd { get; init; }
    }
}

internal sealed record OrphanExecutor(string SqlName, IReadOnlyList<string> CascadedTables);
