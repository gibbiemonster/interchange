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

namespace Interchange.Domain.Schedule.Import;

public enum GtfsFileFormat
{
    Csv,
    GeoJson,
}

public enum GtfsPresence
{
    Required,
    Optional,
    ConditionallyRequired,
    ConditionallyForbidden,
}

public enum GtfsFieldType
{
    Id,
    Text,
    Url,
    Email,
    PhoneNumber,
    LanguageCode,
    Timezone,
    CurrencyCode,
    CurrencyAmount,
    Color,
    Date,
    Time,
    Enum,
    Integer,
    NonNegativeInteger,
    PositiveInteger,
    NonZeroInteger,
    Float,
    NonNegativeFloat,
    PositiveFloat,
    Latitude,
    Longitude,
}

public sealed class GtfsColumnSpec(string name, GtfsFieldType type, GtfsPresence presence, IReadOnlyList<string>? enumValues)
{
    public string Name { get; } = name;
    public GtfsFieldType Type { get; } = type;
    public GtfsPresence Presence { get; } = presence;

    public IReadOnlyList<string>? EnumValues { get; } = enumValues;

    public bool IsRequired => Presence == GtfsPresence.Required;

    public override string ToString() => Name;
}

public sealed class GtfsFileSpec
{
    private readonly Dictionary<string, GtfsColumnSpec> _byName;

    public GtfsFileSpec(
        string file, string table, GtfsFileFormat format, GtfsPresence presence, IReadOnlyList<string> primaryKey,
        IReadOnlyList<GtfsColumnSpec> columns, IReadOnlyList<string> dbOnlyColumns, IReadOnlyList<string> dbOnlyTables)
    {
        File = file;
        Table = table;
        Format = format;
        Presence = presence;
        PrimaryKey = primaryKey;
        Columns = columns;
        DbOnlyColumns = dbOnlyColumns;
        DbOnlyTables = dbOnlyTables;
        _byName = new Dictionary<string, GtfsColumnSpec>(StringComparer.Ordinal);
        foreach (var column in columns)
        {
            if (!_byName.TryAdd(column.Name, column)) throw new FormatException($"{file}: remove the duplicate column '{column.Name}'.");
        }
        foreach (var key in primaryKey)
        {
            if (!_byName.ContainsKey(key)) throw new FormatException($"{file}: declare primary key column '{key}' as a column.");
        }
    }

    public string File { get; }
    public string Table { get; }
    public GtfsFileFormat Format { get; }
    public GtfsPresence Presence { get; }

    public IReadOnlyList<string> PrimaryKey { get; }

    public IReadOnlyList<GtfsColumnSpec> Columns { get; }

    public IReadOnlyList<string> DbOnlyColumns { get; }

    public IReadOnlyList<string> DbOnlyTables { get; }

    public GtfsColumnSpec? FindColumn(string name) => _byName.GetValueOrDefault(name);

    public override string ToString() => File;
}

public sealed class GtfsSpec
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly Dictionary<string, GtfsFileSpec> _byFile;

    public GtfsSpec(string specRevision, IReadOnlyList<GtfsFileSpec> files)
    {
        SpecRevision = specRevision;
        Files = files;
        _byFile = new Dictionary<string, GtfsFileSpec>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            if (!_byFile.TryAdd(file.File, file)) throw new FormatException($"Remove the duplicate file '{file.File}' from the GTFS spec.");
        }
    }

    public string SpecRevision { get; }
    public IReadOnlyList<GtfsFileSpec> Files { get; }

    public GtfsFileSpec? FindFile(string fileName) => _byFile.GetValueOrDefault(fileName);

    public static GtfsSpec FromJson(string json)
    {
        var dto = JsonSerializer.Deserialize<SpecDto>(json, JsonOptions) ?? throw new FormatException("Provide GTFS spec JSON.");
        if (string.IsNullOrWhiteSpace(dto.SpecRevision)) throw new FormatException("Add specRevision to the GTFS spec.");
        var files = (dto.Files ?? []).Select(ToFile).ToArray();
        return new GtfsSpec(dto.SpecRevision, files);
    }

    private static GtfsFileSpec ToFile(FileDto f)
    {
        if (string.IsNullOrWhiteSpace(f.File) || string.IsNullOrWhiteSpace(f.Table)) throw new FormatException("Add 'file' and 'table' to each GTFS spec file entry.");
        var columns = (f.Columns ?? []).Select(c => ToColumn(f.File, c)).ToArray();
        return new GtfsFileSpec(f.File, f.Table, ParseEnum<GtfsFileFormat>(f.Format, f.File), ParseEnum<GtfsPresence>(f.Presence, f.File),
            f.PrimaryKey ?? [], columns, f.DbOnlyColumns ?? [], f.DbOnlyTables ?? []);
    }

    private static GtfsColumnSpec ToColumn(string file, ColumnDto c)
    {
        var where = $"{file}.{c.Name}";
        if (string.IsNullOrWhiteSpace(c.Name)) throw new FormatException($"{where}: add a 'name' to the column.");
        var type = ParseEnum<GtfsFieldType>(c.Type, where);
        IReadOnlyList<string>? enumValues = c.EnumValues?.Select(v => v.ValueKind switch
        {
            JsonValueKind.Number or JsonValueKind.String => v.ToString(),
            _ => throw new FormatException($"{where}: use numbers or strings for enum values."),
        }).ToArray();
        if (type == GtfsFieldType.Enum && enumValues is not { Count: > 0 }) throw new FormatException($"{where}: add enumValues to the Enum column.");
        return new GtfsColumnSpec(c.Name, type, ParseEnum<GtfsPresence>(c.Presence, where), enumValues);
    }

    private static T ParseEnum<T>(string? value, string where) where T : struct, System.Enum =>
        System.Enum.TryParse<T>(value?.Replace("_", "", StringComparison.Ordinal), ignoreCase: true, out var parsed) && System.Enum.IsDefined(parsed)
            ? parsed
            : throw new FormatException($"{where}: use a known {typeof(T).Name}, got '{value}'.");

    private sealed record SpecDto(string? SpecRevision, List<FileDto>? Files);

    private sealed record FileDto(
        string File, string Table, string? Format, string? Presence, List<string>? PrimaryKey, List<ColumnDto>? Columns,
        List<string>? DbOnlyColumns, List<string>? DbOnlyTables);

    private sealed record ColumnDto(
        string Name, string? Type, string? Presence, List<JsonElement>? EnumValues);
}
