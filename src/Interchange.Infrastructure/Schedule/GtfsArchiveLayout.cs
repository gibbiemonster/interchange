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
using Interchange.Domain.Schedule.Import;

namespace Interchange.Infrastructure.Schedule;

internal static class GtfsArchiveLayout
{
    public static IReadOnlyList<(GtfsFileSpec Spec, ZipArchiveEntry Entry)> Resolve(ZipArchive archive, GtfsSpec spec, ImportIssueLog issues)
    {
        var known = spec.Files.ToDictionary(f => f.File, StringComparer.Ordinal);
        var entries = archive.Entries.Where(e => !IsNoise(e)).ToArray();

        var prefix = "";
        var rootHasKnownFile = entries.Any(e => !e.FullName.Contains('/') && known.ContainsKey(e.FullName));
        if (!rootHasKnownFile)
        {
            var folders = entries.Select(e => e.FullName.Split('/')[0] + "/").Distinct(StringComparer.Ordinal).ToArray();
            if (folders.Length == 1 && entries.All(e => e.FullName.Contains('/'))) prefix = folders[0];
        }

        var found = new Dictionary<GtfsFileSpec, ZipArchiveEntry>();
        foreach (var entry in entries)
        {
            var relative = entry.FullName.StartsWith(prefix, StringComparison.Ordinal) ? entry.FullName[prefix.Length..] : entry.FullName;
            if (!relative.Contains('/') && known.TryGetValue(relative, out var fileSpec) && found.TryAdd(fileSpec, entry)) continue;

            issues.Record(IssueSeverity.Info, GtfsIssueCodes.UnknownFile,
                "Ignore the file; it is not in the GTFS spec. Names are case-sensitive and must sit at the archive root.",
                entry.FullName);
        }
        return [.. spec.Files.Where(found.ContainsKey).Select(f => (f, found[f]))];
    }

    private static bool IsNoise(ZipArchiveEntry entry) =>
        entry.FullName.EndsWith('/')
        || entry.FullName.StartsWith("__MACOSX/", StringComparison.Ordinal)
        || entry.Name.StartsWith('.');
}
