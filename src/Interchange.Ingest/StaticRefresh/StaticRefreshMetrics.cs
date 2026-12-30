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

using System.Diagnostics;
using System.Diagnostics.Metrics;
using Interchange.Infrastructure.Telemetry;

namespace Interchange.Ingest.StaticRefresh;

internal sealed class StaticRefreshMetrics
{
    public const string Error = "error";

    private readonly Counter<long> _checks = InterchangeTelemetry.Meter.CreateCounter<long>(
        "static.refresh.checks", unit: "{check}", description: "Count static GTFS source checks by outcome.");

    private readonly Histogram<double> _duration = InterchangeTelemetry.Meter.CreateHistogram<double>(
        "static.refresh.duration", unit: "s", description: "Time one static GTFS check (lock, fetch, import, activation, retention).");

    public void RecordCheck(string feed, string outcome, TimeSpan duration)
    {
        _checks.Add(1, new TagList { { "feed", feed }, { "outcome", outcome } });
        _duration.Record(duration.TotalSeconds, new KeyValuePair<string, object?>("feed", feed));
    }
}
