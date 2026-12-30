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
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Interchange.Infrastructure.Telemetry;

namespace Interchange.Ingest.Realtime;

internal sealed class RealtimeIngestMetrics
{
    public const string WholePoll = "poll";

    private readonly TimeProvider _clock;
    private readonly ConcurrentDictionary<string, DateTimeOffset> _newestHeader = new(StringComparer.Ordinal);
    private readonly Histogram<double> _duration;
    private readonly Counter<long> _errors;

    public RealtimeIngestMetrics(TimeProvider clock)
    {
        _clock = clock;
        _duration = InterchangeTelemetry.Meter.CreateHistogram<double>(
            "rt.poll.duration", unit: "s", description: "Time one realtime poll of a feed (fetch, resolve, publish).");
        _errors = InterchangeTelemetry.Meter.CreateCounter<long>(
            "rt.poll.errors", unit: "{error}", description: "Count failed realtime source fetches and failed polls.");
        InterchangeTelemetry.Meter.CreateObservableGauge(
            "rt.snapshot.age", ObserveAges, unit: "s", description: "Report the age of the newest realtime header timestamp per feed.");
    }

    public void RecordDuration(string feed, TimeSpan duration) =>
        _duration.Record(duration.TotalSeconds, new KeyValuePair<string, object?>("feed", feed));

    public void RecordError(string feed, string source) =>
        _errors.Add(1, new TagList { { "feed", feed }, { "source", source } });

    public void RecordNewestHeader(string feed, DateTimeOffset? header)
    {
        if (header is { } value) _newestHeader[feed] = value;
    }

    public void Forget(string feed) => _newestHeader.TryRemove(feed, out _);

    private IEnumerable<Measurement<double>> ObserveAges()
    {
        var now = _clock.GetUtcNow();
        foreach (var (feed, header) in _newestHeader)
            yield return new Measurement<double>(Math.Max(0, (now - header).TotalSeconds), new KeyValuePair<string, object?>("feed", feed));
    }
}
