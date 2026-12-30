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

namespace Interchange.Infrastructure.Schedule;

internal sealed class GtfsStorageManifest
{
    private static readonly Lazy<GtfsStorageManifest> Loaded = new(() => FromJson(EmbeddedGtfsSpecProvider.ReadEmbeddedJson()));

    private readonly Dictionary<(string Table, string Column), string> _dbTypes;

    private GtfsStorageManifest(Dictionary<(string Table, string Column), string> dbTypes) => _dbTypes = dbTypes;

    public static GtfsStorageManifest Embedded => Loaded.Value;

    public static GtfsStorageManifest FromJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var dbTypes = new Dictionary<(string, string), string>();
        if (!doc.RootElement.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Array)
            throw new FormatException("Add a 'files' array to the GTFS spec.");
        foreach (var file in files.EnumerateArray())
        {
            var table = file.GetProperty("table").GetString() ?? throw new FormatException("Add 'table' to each GTFS spec file entry.");
            if (!file.TryGetProperty("columns", out var columns) || columns.ValueKind != JsonValueKind.Array) continue;
            foreach (var column in columns.EnumerateArray())
            {
                var name = column.GetProperty("name").GetString();
                var dbType = column.TryGetProperty("dbType", out var t) ? t.GetString() : null;
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(dbType))
                    throw new FormatException($"{table}: add 'name' and 'dbType' to every column.");
                dbTypes[(table, name)] = dbType;
            }
        }
        return new GtfsStorageManifest(dbTypes);
    }

    public string DbTypeOf(string table, string column) =>
        _dbTypes.TryGetValue((table, column), out var dbType)
            ? dbType
            : throw new InvalidOperationException($"Add a dbType for gtfs.{table}.{column} in the GTFS spec manifest.");

    internal DbKind KindOf(string table, string column) => DbTypeOf(table, column) switch
    {
        "text" => DbKind.Text,
        "smallint" => DbKind.Smallint,
        "integer" => DbKind.Integer,
        "double precision" => DbKind.Double,
        "numeric" => DbKind.Numeric,
        "date" => DbKind.Date,
        var other => throw new InvalidOperationException($"gtfs.{table}.{column}: use a supported dbType instead of '{other}' in the GTFS spec manifest."),
    };
}
