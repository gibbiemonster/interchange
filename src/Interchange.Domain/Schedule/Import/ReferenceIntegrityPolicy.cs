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

namespace Interchange.Domain.Schedule.Import;

public sealed record ReferenceRule(
    string Key, string File, string Table, string Column, string ReferencedFile, IReadOnlyList<string> CascadedTables);

public sealed record OrphanRemoval(string RuleKey, long Count, string? SampleValue, IReadOnlyDictionary<string, long> DependantsRemoved);

public static class ReferenceIntegrityPolicy
{
    public const string TripsWithoutRoute = "trips_without_route";
    public const string StopTimesWithoutTrip = "stop_times_without_trip";
    public const string StopTimesWithoutStop = "stop_times_without_stop";
    public const string FrequenciesWithoutTrip = "frequencies_without_trip";

    public static IReadOnlyList<ReferenceRule> Rules { get; } =
    [
        new(TripsWithoutRoute, "trips.txt", "trips", "route_id", "routes.txt", ["stop_times", "frequencies"]),
        new(StopTimesWithoutTrip, "stop_times.txt", "stop_times", "trip_id", "trips.txt", []),
        new(StopTimesWithoutStop, "stop_times.txt", "stop_times", "stop_id", "stops.txt", []),
        new(FrequenciesWithoutTrip, "frequencies.txt", "frequencies", "trip_id", "trips.txt", []),
    ];

    public static IReadOnlyDictionary<string, long> Record(IEnumerable<OrphanRemoval> removals, ImportIssueLog issues)
    {
        var removed = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var removal in removals)
        {
            var rule = Rules.FirstOrDefault(r => r.Key == removal.RuleKey)
                ?? throw new InvalidOperationException($"Check that reference rule '{removal.RuleKey}' exists.");
            var unexpected = removal.DependantsRemoved.Keys.Except(rule.CascadedTables, StringComparer.Ordinal).ToArray();
            if (unexpected.Length > 0)
                throw new InvalidOperationException($"Check that rule '{rule.Key}' cascades only to its expected tables; it also cascades to {string.Join(", ", unexpected)}.");
            if (removal.Count == 0) continue;

            issues.Record(IssueSeverity.Error, GtfsIssueCodes.ForeignKeyViolation,
                $"Check that {rule.File}.{rule.Column} references only rows in {rule.ReferencedFile}.",
                rule.File, rule.Column, sample: removal.SampleValue, occurrences: removal.Count);
            Add(rule.Table, removal.Count);
            foreach (var (table, rows) in removal.DependantsRemoved) Add(table, rows);
        }
        return removed;

        void Add(string table, long rows)
        {
            if (rows > 0) removed[table] = removed.GetValueOrDefault(table) + rows;
        }
    }
}
