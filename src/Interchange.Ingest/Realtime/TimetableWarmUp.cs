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

using Microsoft.Extensions.Options;
using Interchange.Application.Realtime;
using Interchange.Domain.Schedule;

namespace Interchange.Ingest.Realtime;

/// <summary>
/// Loads the timetables a feed is matched against before its polls start. A big one takes longer than a poll may, and after a restart
/// every feed needs its own at once, so only a few load at a time.
/// </summary>
internal sealed class TimetableWarmUp(IStopPatternProvider patterns, IOptions<RealtimeIngestOptions> options) : IDisposable
{
    private readonly SemaphoreSlim _turns = new(options.Value.WarmUpConcurrency);

    public async Task LoadAsync(IEnumerable<FeedVersionId> versions, CancellationToken ct)
    {
        foreach (var version in versions)
        {
            await _turns.WaitAsync(ct);
            try { await patterns.GetAsync(version, ct); }
            finally { _turns.Release(); }
        }
    }

    public void Dispose() => _turns.Dispose();
}
