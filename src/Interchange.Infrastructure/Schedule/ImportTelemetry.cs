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

namespace Interchange.Infrastructure.Schedule;

internal static class ImportTelemetry
{
    public static readonly Counter<long> Rows = InterchangeTelemetry.Meter.CreateCounter<long>(
        "import.rows", unit: "{row}", description: "Count rows loaded into GTFS tables by static imports.");

    public static Activity? StartStep(string step, long versionId)
    {
        var activity = InterchangeTelemetry.ActivitySource.StartActivity($"import.{step}");
        activity?.SetTag("interchange.feed_version_id", versionId);
        return activity;
    }
}
