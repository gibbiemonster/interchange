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

using System.IO.Compression;
using System.Text;
using Dapper;
using Microsoft.Extensions.Logging;
using nietras.SeparatedValues;
using Npgsql;
using NpgsqlTypes;
using Interchange.Application.Schedule;
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Import;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Schedule;

internal sealed class NpgsqlGtfsBulkLoader(NpgsqlDataSource dataSource, GtfsStorageManifest storage, ILogger<NpgsqlGtfsBulkLoader> logger)
    : IGtfsBulkLoader
{
    private const int BulkCommandTimeoutSeconds = 0;

    public async Task<IReadOnlyDictionary<string, long>> LoadAsync(
        FeedVersionId versionId, string archivePath, GtfsSpec spec, ImportIssueLog issues, CancellationToken ct)
    {
        using var activity = ImportTelemetry.StartStep("bulk_load", versionId.Value);
        using var archive = ZipFile.OpenRead(archivePath);
        var feedSlug = await FeedSlugAsync(versionId, ct);
        var files = GtfsArchiveLayout.Resolve(archive, spec, issues);

        foreach (var required in spec.Files.Where(f => f.Presence == GtfsPresence.Required && !files.Any(x => x.Spec == f)))
        {
            issues.Record(IssueSeverity.Error, GtfsIssueCodes.MissingRequiredFile, "Add the required file to the archive.", required.File);
        }

        var rows = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var (fileSpec, entry) in files)
        {
            ct.ThrowIfCancellationRequested();
            using var fileActivity = ImportTelemetry.StartStep("load_file", versionId.Value);
            fileActivity?.SetTag("interchange.gtfs.file", fileSpec.File);

            var loaded = fileSpec.Format == GtfsFileFormat.GeoJson
                ? await LoadLocationsAsync(versionId, fileSpec, entry, issues, ct)
                : await LoadCsvAsync(versionId, fileSpec, entry, issues, ct);

            rows[fileSpec.Table] = loaded;
            fileActivity?.SetTag("interchange.gtfs.rows", loaded);
            ImportTelemetry.Rows.Add(loaded, new KeyValuePair<string, object?>("feed", feedSlug), new KeyValuePair<string, object?>("file", fileSpec.File));
            logger.LogDebug("Version {Version}: load {Rows} rows from {File}", versionId, loaded, fileSpec.File);
        }
        return rows;
    }

    private async Task<long> LoadCsvAsync(FeedVersionId versionId, GtfsFileSpec fileSpec, ZipArchiveEntry entry, ImportIssueLog issues, CancellationToken ct)
    {
        await using var entryStream = entry.Open();
        using var text = new StreamReader(entryStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 1 << 16);
        using var reader = new SepReaderOptions(Sep.New(','))
        {
            HasHeader = false,
            Unescape = true,
            DisableColCountCheck = true,
        }.From(text);

        if (!reader.MoveNext())
        {
            issues.Record(IssueSeverity.Warning, GtfsIssueCodes.MalformedRow, "Add a header row; the file is empty.", fileSpec.File);
            return 0;
        }
        var mapper = new GtfsCsvRowMapper(fileSpec, storage, ReadHeader(reader), issues);
        var keyed = fileSpec.PrimaryKey.Count > 0;
        var columns = SqlTemplate.IdentifierList(mapper.CopyColumns);
        var table = SqlTemplate.Identifier(fileSpec.Table);

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (keyed)
        {
            // Dropping repeated keys sorts the whole file; with the server's usual memory, stop_times goes to disk in small pieces.
            await connection.ExecuteAsync(new CommandDefinition(Sql.Get("Schedule.Bulk.RaiseSortMemory"), transaction: transaction, cancellationToken: ct));
            await connection.ExecuteAsync(new CommandDefinition(
                SqlTemplate.Render("Schedule.Bulk.CreateStage", ("table", table), ("columns", columns)), transaction: transaction, cancellationToken: ct));
        }

        var copySql = keyed
            ? SqlTemplate.Render("Schedule.Bulk.CopyIntoStage", ("columns", columns))
            : SqlTemplate.Render("Schedule.Bulk.CopyIntoTable", ("table", table), ("columns", columns));

        ulong written;
        var values = new GtfsValue[fileSpec.Columns.Count];
        await using (var importer = await connection.BeginBinaryImportAsync(copySql, ct))
        {
            while (reader.MoveNext())
            {
                if (MapCurrent(reader, mapper, values, out var line, out var extras) != RowOutcome.Keep) continue;

                await importer.StartRowAsync(ct);
                await importer.WriteAsync(keyed ? line : versionId.Value, NpgsqlDbType.Bigint, ct);
                for (var j = 0; j < values.Length; j++) await WriteValueAsync(importer, mapper.Kinds[j], values[j], fileSpec, j, ct);
                if (extras is null) await importer.WriteNullAsync(ct);
                else await importer.WriteAsync(extras, NpgsqlDbType.Jsonb, ct);
            }
            written = await importer.CompleteAsync(ct);
        }

        long inserted = (long)written;
        if (keyed)
        {
            var key = SqlTemplate.IdentifierList(fileSpec.PrimaryKey);
            inserted = await connection.ExecuteAsync(new CommandDefinition(
                SqlTemplate.Render("Schedule.Bulk.InsertFromStage", ("table", table), ("columns", columns), ("key", key)),
                new { version = versionId.Value }, transaction, BulkCommandTimeoutSeconds, cancellationToken: ct));
            var dropped = (long)written - inserted;
            if (dropped > 0)
            {
                await RecordDuplicatesAsync(connection, transaction, SqlTemplate.Render("Schedule.Bulk.FindDuplicateKeys", ("key", key)),
                    fileSpec, dropped, $"Remove duplicate rows for key ({string.Join(", ", fileSpec.PrimaryKey)}); keep the first row and drop the rest.",
                    issues, ct);
            }
        }

        await transaction.CommitAsync(ct);
        return inserted;
    }

    private async Task<long> LoadLocationsAsync(FeedVersionId versionId, GtfsFileSpec fileSpec, ZipArchiveEntry entry, ImportIssueLog issues, CancellationToken ct)
    {
        IReadOnlyList<GeoJsonLocation> features;
        await using (var entryStream = entry.Open())
        {
            features = await GeoJsonLocationsReader.ReadAsync(entryStream, fileSpec.File, issues, ct);
        }
        if (features.Count == 0) return 0;

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(Sql.Get("Schedule.Bulk.CreateLocationsStage"), transaction: transaction, cancellationToken: ct));

        ulong written;
        await using (var importer = await connection.BeginBinaryImportAsync(SqlTemplate.Render("Schedule.Bulk.CopyIntoLocationsStage"), ct))
        {
            foreach (var f in features)
            {
                await importer.StartRowAsync(ct);
                await importer.WriteAsync(f.FeatureNumber, NpgsqlDbType.Bigint, ct);
                await importer.WriteAsync(f.Id, NpgsqlDbType.Text, ct);
                await WriteTextOrNullAsync(importer, f.StopName, ct);
                await WriteTextOrNullAsync(importer, f.StopDesc, ct);
                await importer.WriteAsync(f.GeometryJson, NpgsqlDbType.Text, ct);
                if (f.ExtrasJson is null) await importer.WriteNullAsync(ct);
                else await importer.WriteAsync(f.ExtrasJson, NpgsqlDbType.Jsonb, ct);
            }
            written = await importer.CompleteAsync(ct);
        }

        var inserted = (long)await connection.ExecuteAsync(new CommandDefinition(
            Sql.Get("Schedule.Bulk.InsertLocationsFromStage"), new { version = versionId.Value }, transaction, BulkCommandTimeoutSeconds, cancellationToken: ct));
        var dropped = (long)written - inserted;
        if (dropped > 0)
        {
            await RecordDuplicatesAsync(connection, transaction, Sql.Get("Schedule.Bulk.FindDuplicateLocations"), fileSpec, dropped,
                "Remove duplicate feature ids; keep the first feature and drop the rest.", issues, ct);
        }
        await transaction.CommitAsync(ct);
        return inserted;
    }

    private static async Task RecordDuplicatesAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, string findSql, GtfsFileSpec fileSpec, long dropped, string message,
        ImportIssueLog issues, CancellationToken ct)
    {
        var samples = (await connection.QueryAsync<DuplicateKeyRow>(new CommandDefinition(
            findSql, new { limit = ImportIssueLog.DefaultMaxSamples }, transaction, BulkCommandTimeoutSeconds, cancellationToken: ct))).ToArray();
        var firstRow = samples.Length > 0 ? samples.Min(s => s.FirstDuplicateRow) : 0;
        for (long i = 0; i < dropped; i++)
        {
            issues.RecordSkippedRow(fileSpec.File, firstRow, GtfsIssueCodes.DuplicateKey, message,
                sample: i < samples.Length ? samples[i].KeyValue : null);
        }
    }

    private static List<string> ReadHeader(SepReader reader)
    {
        var row = reader.Current;
        var header = new List<string>(row.ColCount);
        for (var i = 0; i < row.ColCount; i++) header.Add(row[i].ToString());
        return header;
    }

    private static RowOutcome MapCurrent(SepReader reader, GtfsCsvRowMapper mapper, GtfsValue[] values, out long line, out string? extras)
    {
        var row = reader.Current;
        line = row.LineNumberFrom;
        return mapper.Map(row, values, out extras);
    }

    private static Task WriteValueAsync(NpgsqlBinaryImporter importer, DbKind kind, GtfsValue value, GtfsFileSpec fileSpec, int column, CancellationToken ct)
    {
        if (value.Kind == GtfsValueKind.Null) return importer.WriteNullAsync(ct);
        return (kind, value.Kind) switch
        {
            (DbKind.Text, GtfsValueKind.Text) => importer.WriteAsync(value.Text!, NpgsqlDbType.Text, ct),
            (DbKind.Smallint, GtfsValueKind.Integer) => importer.WriteAsync((short)value.Integer, NpgsqlDbType.Smallint, ct),
            (DbKind.Integer, GtfsValueKind.Integer) => importer.WriteAsync((int)value.Integer, NpgsqlDbType.Integer, ct),
            (DbKind.Double, GtfsValueKind.Float) => importer.WriteAsync(value.Float, NpgsqlDbType.Double, ct),
            (DbKind.Numeric, GtfsValueKind.Decimal) => importer.WriteAsync(value.Decimal, NpgsqlDbType.Numeric, ct),
            (DbKind.Date, GtfsValueKind.Date) => importer.WriteAsync(value.Date, NpgsqlDbType.Date, ct),
            _ => throw new InvalidOperationException(
                $"{fileSpec.File}.{fileSpec.Columns[column].Name}: parsed a {value.Kind} value for a {kind} column; align the GTFS spec type with the storage manifest dbType."),
        };
    }

    private static Task WriteTextOrNullAsync(NpgsqlBinaryImporter importer, string? value, CancellationToken ct) =>
        value is null ? importer.WriteNullAsync(ct) : importer.WriteAsync(value, NpgsqlDbType.Text, ct);

    private async Task<string> FeedSlugAsync(FeedVersionId versionId, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            Sql.Get("Schedule.GetFeedSlugForVersion"), new { version = versionId.Value }, cancellationToken: ct)) ?? "unknown";
    }

    private sealed class DuplicateKeyRow
    {
        public long FirstDuplicateRow { get; init; }
        public string? KeyValue { get; init; }
        public long Dropped { get; init; }
    }
}
