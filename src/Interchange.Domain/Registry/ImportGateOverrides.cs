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

namespace Interchange.Domain.Registry;

public sealed record ImportGateOverrides
{
    public static ImportGateOverrides None { get; } = new();

    public double? MaxRowCountChange
    {
        get;
        init => field = value is { } v ? GateThreshold.NonNegative(v, nameof(MaxRowCountChange)) : null;
    }

    public double? MaxSkipRatio
    {
        get;
        init => field = value is { } v ? GateThreshold.Ratio(v, nameof(MaxSkipRatio)) : null;
    }

    public double? MaxTableLossRatio
    {
        get;
        init => field = value is { } v ? GateThreshold.Ratio(v, nameof(MaxTableLossRatio)) : null;
    }

    public long? MaxTripsWithFewerThanTwoStopTimes
    {
        get;
        init => field = value is { } v ? GateThreshold.NonNegative(v, nameof(MaxTripsWithFewerThanTwoStopTimes)) : null;
    }

    public bool? RequireServiceCalendar { get; init; }

    public bool IsEmpty => this == None;
}
