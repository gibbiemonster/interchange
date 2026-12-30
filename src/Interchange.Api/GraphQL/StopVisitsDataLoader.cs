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
using Interchange.Application.Query;
using Interchange.Domain.Realtime;
using Interchange.Infrastructure.Telemetry;

namespace Interchange.Api.GraphQL;

internal sealed class StopVisitsDataLoader(DepartureBoardHandler boards, IBatchScheduler scheduler, DataLoaderOptions options)
    : BatchDataLoader<DepartureBoardQuery, IReadOnlyList<StopVisit>>(scheduler, options)
{
    private static readonly Histogram<double> Latency = InterchangeTelemetry.Meter.CreateHistogram<double>(
        "api.departures.latency", unit: "s", description: "Measure the time to build one batch of departure and arrival boards.");

    protected override async Task<IReadOnlyDictionary<DepartureBoardQuery, IReadOnlyList<StopVisit>>> LoadBatchAsync(
        IReadOnlyList<DepartureBoardQuery> keys, CancellationToken ct)
    {
        var started = Stopwatch.GetTimestamp();
        var results = await boards.HandleManyAsync(keys, ct);
        Latency.Record(Stopwatch.GetElapsedTime(started).TotalSeconds);
        return keys.Select((k, i) => (k, results[i])).ToDictionary(x => x.k, x => x.Item2);
    }
}
