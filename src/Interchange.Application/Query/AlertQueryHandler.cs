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

public sealed class AlertQueryHandler(FeedDirectory feeds, IRealtimeReader realtime, TimeProvider clock)
{
    public async Task<IReadOnlyList<RtAlert>> HandleAsync(FeedSlug feed, AlertQuery query, CancellationToken ct)
    {
        var context = await feeds.GetAsync(feed, ct);
        if (context is null) return [];
        var generation = await realtime.GetCurrentAsync(feed, ct);
        if (generation is null) return [];
        var now = clock.GetUtcNow();
        if (!generation.Meta.AlertsVisible(context.Feed.StalenessThreshold, now)) return [];
        var alerts = await realtime.GetAlertsAsync(generation, query, ct);
        return [.. alerts.Where(a => a.IsActiveAt(now))];
    }

    public async Task<IReadOnlyList<RtAlert>> GetByIdAsync(FeedSlug feed, IReadOnlyCollection<string> alertIds, CancellationToken ct)
    {
        if (alertIds.Count == 0) return [];
        var context = await feeds.GetAsync(feed, ct);
        if (context is null) return [];
        var generation = await realtime.GetCurrentAsync(feed, ct);
        if (generation is null || !generation.Meta.AlertsVisible(context.Feed.StalenessThreshold, clock.GetUtcNow())) return [];
        return await realtime.GetAlertsByIdAsync(generation, alertIds, ct);
    }
}
