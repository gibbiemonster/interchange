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

using Interchange.Domain.Registry;

namespace Interchange.Domain.Schedule.Import;

public sealed record ImportGateOptions
{
    public static ImportGateOptions Default { get; } = new();

    public IReadOnlyList<string> RequiredTables { get; init; } = ["agency", "stops", "routes", "trips", "stop_times"];

    public bool RequireServiceCalendar { get; init; } = true;

    public IReadOnlyList<string> RowCountDeltaTables { get; init; } = ["stop_times", "trips", "stops"];

    public double MaxRowCountChange
    {
        get;
        init => field = GateThreshold.NonNegative(value, nameof(MaxRowCountChange));
    } = 0.5;

    public double MaxSkipRatio
    {
        get;
        init => field = GateThreshold.Ratio(value, nameof(MaxSkipRatio));
    } = 0.01;

    public IReadOnlyList<string> LossRatioTables { get; init; } =
        ["agency", "stops", "routes", "trips", "stop_times", "frequencies", "calendar", "calendar_dates"];

    public double MaxTableLossRatio
    {
        get;
        init => field = GateThreshold.Ratio(value, nameof(MaxTableLossRatio));
    } = 0.05;

    public long MaxTripsWithFewerThanTwoStopTimes
    {
        get;
        init => field = GateThreshold.NonNegative(value, nameof(MaxTripsWithFewerThanTwoStopTimes));
    }

    public ImportGateOptions With(ImportGateOverrides overrides) => this with
    {
        MaxRowCountChange = overrides.MaxRowCountChange ?? MaxRowCountChange,
        MaxSkipRatio = overrides.MaxSkipRatio ?? MaxSkipRatio,
        MaxTableLossRatio = overrides.MaxTableLossRatio ?? MaxTableLossRatio,
        MaxTripsWithFewerThanTwoStopTimes = overrides.MaxTripsWithFewerThanTwoStopTimes ?? MaxTripsWithFewerThanTwoStopTimes,
        RequireServiceCalendar = overrides.RequireServiceCalendar ?? RequireServiceCalendar,
    };
}
