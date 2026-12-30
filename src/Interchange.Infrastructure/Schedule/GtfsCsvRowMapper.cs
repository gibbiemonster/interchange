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

using System.Buffers;
using System.Text;
using System.Text.Json;
using nietras.SeparatedValues;
using Interchange.Domain.Schedule.Import;

namespace Interchange.Infrastructure.Schedule;

internal sealed class GtfsCsvRowMapper
{
    private const int MaxSampleLength = 64;

    private readonly ImportIssueLog _issues;
    private readonly int[] _csvIndexBySpecColumn;
    private readonly bool[] _skipRowWhenInvalid;
    private readonly (int Index, string Name)[] _extraColumns;
    private readonly ArrayBufferWriter<byte> _extrasBuffer = new(256);

    public GtfsCsvRowMapper(GtfsFileSpec spec, GtfsStorageManifest storage, IReadOnlyList<string> header, ImportIssueLog issues)
    {
        Spec = spec;
        _issues = issues;
        HeaderCount = header.Count;
        Kinds = [.. spec.Columns.Select(c => storage.KindOf(spec.Table, c.Name))];

        _csvIndexBySpecColumn = new int[spec.Columns.Count];
        Array.Fill(_csvIndexBySpecColumn, -1);
        _skipRowWhenInvalid = [.. spec.Columns.Select(c => c.IsRequired || spec.PrimaryKey.Contains(c.Name))];

        var extras = new List<(int, string)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < header.Count; i++)
        {
            var name = header[i].Trim().TrimStart('﻿').Trim();
            if (name.Length == 0) continue;
            if (!seen.Add(name))
            {
                issues.Record(IssueSeverity.Warning, GtfsIssueCodes.MalformedRow,
                    "Remove the duplicate header column; only the first occurrence is read.", spec.File, name, rowNumber: 1);
                continue;
            }

            var specIndex = IndexOf(spec, name);
            if (specIndex >= 0)
            {
                _csvIndexBySpecColumn[specIndex] = i;
            }
            else
            {
                extras.Add((i, name));
                issues.Record(IssueSeverity.Info, GtfsIssueCodes.UnknownColumn,
                    "Store values of this column in extras; the GTFS spec does not define it.", spec.File, name, rowNumber: 1);
            }
        }
        _extraColumns = [.. extras];

        for (var j = 0; j < spec.Columns.Count; j++)
        {
            if (_csvIndexBySpecColumn[j] < 0 && spec.Columns[j].IsRequired)
            {
                issues.Record(IssueSeverity.Error, GtfsIssueCodes.MissingRequiredColumn,
                    "Add the required column to the header; every row will lack it.", spec.File, spec.Columns[j].Name, rowNumber: 1);
            }
        }
    }

    public GtfsFileSpec Spec { get; }

    public int HeaderCount { get; }

    public DbKind[] Kinds { get; }

    public IEnumerable<string> CopyColumns => Spec.Columns.Select(c => c.Name).Append("extras");

    public RowOutcome Map(SepReader.Row row, GtfsValue[] values, out string? extrasJson)
    {
        extrasJson = null;
        var colCount = row.ColCount;
        if (colCount <= 1 && row[0].Span.Trim().IsEmpty && HeaderCount > 1) return RowOutcome.Blank;

        var line = (long)row.LineNumberFrom;
        if (colCount != HeaderCount)
        {
            _issues.Record(IssueSeverity.Warning, GtfsIssueCodes.MalformedRow,
                "Match the field count to the header; missing fields are read as empty and extra fields are ignored.",
                Spec.File, rowNumber: line, sample: $"{colCount} fields, header has {HeaderCount}");
        }

        for (var j = 0; j < values.Length; j++)
        {
            var column = Spec.Columns[j];
            var index = _csvIndexBySpecColumn[j];
            var raw = index >= 0 && index < colCount ? row[index].Span : [];
            var result = GtfsFieldParser.Parse(column, raw);
            if (result.Outcome is GtfsFieldOutcome.Ok or GtfsFieldOutcome.Coerced && !FitsColumn(Kinds[j], result.Value))
                result = GtfsFieldResult.Invalid(GtfsIssueCodes.OutOfRange);
            switch (result.Outcome)
            {
                case GtfsFieldOutcome.Null:
                    values[j] = GtfsValue.Null;
                    break;
                case GtfsFieldOutcome.Ok:
                    values[j] = result.Value;
                    break;
                case GtfsFieldOutcome.Coerced:
                    values[j] = result.Value;
                    _issues.Record(IssueSeverity.Warning, result.IssueCode!, "Keep the normalized value.",
                        Spec.File, column.Name, line, Sample(raw));
                    break;
                default:
                    if (_skipRowWhenInvalid[j])
                    {
                        _issues.RecordSkippedRow(Spec.File, line, result.IssueCode!,
                            "Skip the row; a required or key field is missing or unusable.", column.Name, Sample(raw));
                        return RowOutcome.Skip;
                    }
                    values[j] = GtfsValue.Null;
                    _issues.Record(IssueSeverity.Warning, result.IssueCode!, "Store the invalid value as NULL.",
                        Spec.File, column.Name, line, Sample(raw));
                    break;
            }
        }

        if (_extraColumns.Length > 0) extrasJson = BuildExtras(row, colCount);
        return RowOutcome.Keep;
    }

    private string? BuildExtras(SepReader.Row row, int colCount)
    {
        _extrasBuffer.ResetWrittenCount();
        var any = false;
        using (var writer = new Utf8JsonWriter(_extrasBuffer))
        {
            writer.WriteStartObject();
            foreach (var (index, name) in _extraColumns)
            {
                if (index >= colCount) continue;
                var value = row[index].Span.Trim();
                if (value.IsEmpty) continue;
                writer.WriteString(name, value);
                any = true;
            }
            writer.WriteEndObject();
        }
        return any ? Encoding.UTF8.GetString(_extrasBuffer.WrittenSpan) : null;
    }

    private static string Sample(ReadOnlySpan<char> raw) =>
        raw.Length <= MaxSampleLength ? new string(raw) : string.Concat(raw[..MaxSampleLength], "…");

    private static int IndexOf(GtfsFileSpec spec, string name)
    {
        for (var j = 0; j < spec.Columns.Count; j++)
        {
            if (string.Equals(spec.Columns[j].Name, name, StringComparison.Ordinal)) return j;
        }
        return -1;
    }

    private static bool FitsColumn(DbKind kind, GtfsValue value) => value.Kind != GtfsValueKind.Integer || kind switch
    {
        DbKind.Smallint => value.Integer is >= short.MinValue and <= short.MaxValue,
        DbKind.Integer => value.Integer is >= int.MinValue and <= int.MaxValue,
        _ => true,
    };
}
