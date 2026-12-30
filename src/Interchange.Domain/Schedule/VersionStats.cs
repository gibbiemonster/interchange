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

using Interchange.Domain.SharedKernel;

namespace Interchange.Domain.Schedule;

public sealed class VersionStats
{
    private static readonly IReadOnlyDictionary<string, long> NoRows = new Dictionary<string, long>();

    public VersionStats(
        IReadOnlyDictionary<string, long> rowCounts, long tripsWithFewerThanTwoStopTimes, long rowsLoaded, long rowsSkipped,
        IReadOnlyDictionary<string, long>? rowsSkippedByTable = null, IReadOnlyDictionary<string, long>? rowsRemovedByTable = null,
        IReadOnlyDictionary<string, long>? rowsLoadedByTable = null)
    {
        if (rowCounts.Values.Any(v => v < 0)) throw new DomainException("Set row counts to zero or more.");
        if (tripsWithFewerThanTwoStopTimes < 0 || rowsLoaded < 0 || rowsSkipped < 0) throw new DomainException("Set counts to zero or more.");
        if ((rowsSkippedByTable ?? NoRows).Values.Any(v => v < 0) || (rowsRemovedByTable ?? NoRows).Values.Any(v => v < 0)
            || (rowsLoadedByTable ?? NoRows).Values.Any(v => v < 0))
            throw new DomainException("Set per-table counts to zero or more.");
        RowCounts = new Dictionary<string, long>(rowCounts, StringComparer.Ordinal);
        TripsWithFewerThanTwoStopTimes = tripsWithFewerThanTwoStopTimes;
        RowsLoaded = rowsLoaded;
        RowsSkipped = rowsSkipped;
        RowsSkippedByTable = new Dictionary<string, long>(rowsSkippedByTable ?? NoRows, StringComparer.Ordinal);
        RowsRemovedByTable = new Dictionary<string, long>(rowsRemovedByTable ?? NoRows, StringComparer.Ordinal);
        RowsLoadedByTable = new Dictionary<string, long>(rowsLoadedByTable ?? NoRows, StringComparer.Ordinal);
    }

    public IReadOnlyDictionary<string, long> RowCounts { get; }
    public long TripsWithFewerThanTwoStopTimes { get; }
    public long RowsLoaded { get; }
    public long RowsSkipped { get; }
    public IReadOnlyDictionary<string, long> RowsSkippedByTable { get; }
    public IReadOnlyDictionary<string, long> RowsRemovedByTable { get; }
    public IReadOnlyDictionary<string, long> RowsLoadedByTable { get; }

    public long Rows(string table) => RowCounts.TryGetValue(table, out var n) ? n : 0;

    public long RowsLost(string table) =>
        (RowsSkippedByTable.TryGetValue(table, out var skipped) ? skipped : 0) + (RowsRemovedByTable.TryGetValue(table, out var removed) ? removed : 0);

    public double SkipRatio => RowsLoaded + RowsSkipped == 0 ? 0 : (double)RowsSkipped / (RowsLoaded + RowsSkipped);

    public double LossRatio(string table)
    {
        var lost = RowsLost(table);
        var total = RowsLoadedByTable.TryGetValue(table, out var loaded)
            ? loaded + (RowsSkippedByTable.TryGetValue(table, out var skipped) ? skipped : 0)
            : Rows(table) + lost;
        return total == 0 ? 0 : Math.Min(1, (double)lost / total);
    }
}
