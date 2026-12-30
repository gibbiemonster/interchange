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

using System.Globalization;

namespace Interchange.Domain.Schedule.Import;

public static class ImportGatePolicy
{
    public static GateDecision Evaluate(VersionStats candidate, VersionStats? previous, ImportGateOptions options)
    {
        var violations = new List<GateViolation>();

        foreach (var table in options.RequiredTables)
        {
            if (candidate.Rows(table) == 0)
                violations.Add(new(GtfsIssueCodes.GateRequiredTableEmpty, table, $"Load rows into required table '{table}'."));
        }

        if (options.RequireServiceCalendar && candidate.Rows("calendar") + candidate.Rows("calendar_dates") == 0)
            violations.Add(new(GtfsIssueCodes.GateNoServiceCalendar, null, "Add rows to 'calendar' or 'calendar_dates'; the feed defines no service."));

        if (candidate.TripsWithFewerThanTwoStopTimes > options.MaxTripsWithFewerThanTwoStopTimes)
            violations.Add(new(GtfsIssueCodes.GateShortTrips, "trips", $"Give each trip at least two stop_times; {candidate.TripsWithFewerThanTwoStopTimes} trip(s) have fewer (allowed: {options.MaxTripsWithFewerThanTwoStopTimes})."));

        if (previous is not null)
        {
            foreach (var table in options.RowCountDeltaTables)
            {
                var before = previous.Rows(table);
                if (before == 0) continue;
                var after = candidate.Rows(table);
                var change = Math.Abs(after - before) / (double)before;
                if (change > options.MaxRowCountChange)
                    violations.Add(new(GtfsIssueCodes.GateRowCountDelta, table, $"'{table}' changed from {before} to {after} rows ({Percent(change)}); limit the change to {Percent(options.MaxRowCountChange)}."));
            }
        }

        if (candidate.SkipRatio > options.MaxSkipRatio)
            violations.Add(new(GtfsIssueCodes.GateSkipRatio, null, $"{candidate.RowsSkipped} row(s) skipped ({Percent(candidate.SkipRatio)}); limit skipped rows to {Percent(options.MaxSkipRatio)}."));

        foreach (var table in options.LossRatioTables)
        {
            var ratio = candidate.LossRatio(table);
            if (ratio > options.MaxTableLossRatio)
                violations.Add(new(GtfsIssueCodes.GateTableLossRatio, table, $"'{table}' lost {candidate.RowsLost(table)} of {candidate.Rows(table) + candidate.RowsLost(table)} row(s) ({Percent(ratio)}) to skipped rows and broken references; limit table loss to {Percent(options.MaxTableLossRatio)}."));
        }

        return violations.Count == 0 ? GateDecision.Pass : GateDecision.Reject(violations);
    }

    private static string Percent(double ratio) => ratio.ToString("P1", CultureInfo.InvariantCulture);
}
