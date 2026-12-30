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

using Interchange.Application.Realtime;
using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;

namespace Interchange.Application.Query;

public sealed record FeedRealtimeView(RealtimeStatus Status, DateTimeOffset? LastRealtimeAt, long? Generation);

public sealed class FeedStatusHandler(FeedDirectory feeds, IRealtimeReader realtime, TimeProvider clock)
{
    public async Task<FeedRealtimeView> HandleAsync(FeedSlug feed, CancellationToken ct)
    {
        var row = (await feeds.ListAsync(ct)).FirstOrDefault(f => f.Slug == feed);
        if (row is null || row.RealtimeSources.Count == 0) return new FeedRealtimeView(RealtimeStatus.None, null, null);
        var generation = await realtime.GetCurrentAsync(feed, ct);
        if (generation is null)
            return new FeedRealtimeView(RealtimeHealth.Combine([.. row.RealtimeSources.Select(_ => RealtimeStatus.Down)]), null, null);
        var now = clock.GetUtcNow();
        var statuses = row.RealtimeSources.Select(s => generation.Meta.SourceStatus(s.SourceId, row.StalenessThreshold, now)).ToList();
        return new FeedRealtimeView(RealtimeHealth.Combine(statuses), generation.Meta.LatestHeaderTimestamp, generation.Number);
    }
}
