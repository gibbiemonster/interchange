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

using System.Text;

namespace Interchange.Infrastructure.Postgres;

internal static class SqlTemplate
{
    public static string Render(string sqlName, params (string Name, string Value)[] values)
    {
        var sb = new StringBuilder();
        foreach (var line in Sql.Get(sqlName).Split('\n'))
        {
            if (line.TrimStart().StartsWith("--", StringComparison.Ordinal)) continue;
            sb.Append(line.TrimEnd('\r')).Append('\n');
        }
        foreach (var (name, value) in values) sb.Replace("{{" + name + "}}", value);

        var rendered = sb.ToString().Trim();
        var leftover = rendered.IndexOf("{{", StringComparison.Ordinal);
        if (leftover >= 0)
            throw new InvalidOperationException($"Render every placeholder in SQL template '{sqlName}'; an unrendered one is near '{rendered[leftover..Math.Min(rendered.Length, leftover + 30)]}'.");
        return rendered;
    }

    public static string Identifier(string name) => "\"" + name.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    public static string IdentifierList(IEnumerable<string> names) => string.Join(", ", names.Select(Identifier));
}
