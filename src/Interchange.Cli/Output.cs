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

using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Interchange.Cli;

/// <summary>Writes a result as JSON, or for a person: a list becomes a table, and anything else a list of its properties.</summary>
internal static partial class Output
{
    private const string Nothing = "–";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        // The output goes to a terminal, never into a web page.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static void Write(TextWriter to, object result, bool json)
    {
        if (json) to.WriteLine(JsonSerializer.Serialize(result, Json));
        else if (AsRows(result) is { } rows) WriteTable(to, rows);
        else WriteProperties(to, result);
    }

    private static void WriteProperties(TextWriter to, object result)
    {
        var properties = result.GetType().GetProperties().Select(p => (Name: Words(p.Name), Value: p.GetValue(result))).ToArray();
        var width = properties.Where(p => AsRows(p.Value) is null).Max(p => p.Name.Length);
        foreach (var (name, value) in properties)
        {
            if (AsRows(value) is { } rows)
            {
                to.WriteLine();
                to.WriteLine($"{name}:");
                WriteTable(to, rows);
            }
            else
            {
                to.WriteLine($"{name.PadRight(width)}  {Cell(value)}");
            }
        }
    }

    private static void WriteTable(TextWriter to, IReadOnlyList<object> rows)
    {
        if (rows.Count == 0)
        {
            to.WriteLine("(none)");
            return;
        }
        PropertyInfo[] columns = rows[0].GetType().GetProperties();
        string[][] lines = [[.. columns.Select(c => Words(c.Name).ToUpperInvariant())], .. rows.Select(r => columns.Select(c => Cell(c.GetValue(r))).ToArray())];
        var widths = columns.Select((_, i) => lines.Max(line => line[i].Length)).ToArray();
        foreach (var line in lines) to.WriteLine(string.Join("  ", line.Select((cell, i) => cell.PadRight(widths[i]))).TrimEnd());
    }

    private static IReadOnlyList<object>? AsRows(object? value) => value is IEnumerable<object> list and not IEnumerable<string> ? [.. list] : null;

    private static string Cell(object? value) => value switch
    {
        null or "" => Nothing,
        bool yes => yes ? "yes" : "no",
        DateTimeOffset at => at.UtcDateTime.ToString("yyyy-MM-dd HH:mm'Z'", CultureInfo.InvariantCulture),
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        Enum name => Words(name.ToString()),
        // A line break in an error message would break the table.
        string text => LineBreaks().Replace(text, " "),
        IEnumerable list => Cell(string.Join(", ", list.Cast<object>())),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)!,
    };

    private static string Words(string name) => WordStart().Replace(name, " $0").ToLowerInvariant();

    [GeneratedRegex("(?<=[a-z])[A-Z]")]
    private static partial Regex WordStart();

    [GeneratedRegex(@"\s*[\r\n]+\s*")]
    private static partial Regex LineBreaks();
}
