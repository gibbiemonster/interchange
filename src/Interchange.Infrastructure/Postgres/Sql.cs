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

using System.Collections.Concurrent;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Interchange.Infrastructure.Postgres;

internal static partial class Sql
{
    private static readonly Assembly Asm = typeof(Sql).Assembly;
    private static readonly ConcurrentDictionary<string, string> Cache = new();

    public static string Get(string name) => Cache.GetOrAdd(name, Load);

    private static string Load(string name)
    {
        var resource = $"Interchange.Infrastructure.Sql.{name}.sql";
        using var stream = Asm.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException(
                $"Embed SQL '{name}' as resource '{resource}' (Sql/{name.Replace('.', '/')}.sql). " +
                $"Available: {string.Join(", ", Asm.GetManifestResourceNames().Where(n => n.StartsWith("Interchange.Infrastructure.Sql.")))}");
        using var reader = new StreamReader(stream);
        return Include.Replace(reader.ReadToEnd(), fragment => Get(fragment.Groups[1].Value).TrimEnd());
    }

    /// <summary>{{&gt; Query.Fragments.StopColumns}} stands for that file's text, so columns several queries return are written once.</summary>
    [GeneratedRegex(@"\{\{>\s*([A-Za-z0-9_.]+)\s*\}\}")]
    private static partial Regex Include { get; }
}
