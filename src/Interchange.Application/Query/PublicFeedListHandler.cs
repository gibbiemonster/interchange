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

using Interchange.Application.Registry;
using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;

namespace Interchange.Application.Query;

public sealed record PublicFeed(
    FeedSlug Slug,
    string Name,
    OrgRow Org,
    string? Timezone,
    DateOnly? ServiceStartDate,
    DateOnly? ServiceEndDate,
    RealtimeStatus RealtimeStatus,
    DateTimeOffset? LastRealtimeAt);

public sealed record PublicFeedList(DateTimeOffset GeneratedAt, IReadOnlyList<PublicFeed> Feeds);

public sealed class PublicFeedListCache(TimeProvider clock)
{
    internal static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

    private const string AllFeeds = "all";

    private readonly AsyncMemo<string, PublicFeedList> _list = new(CacheDuration, clock: clock);

    internal Task<PublicFeedList> GetOrLoadAsync(Func<Task<PublicFeedList>> load, CancellationToken ct) =>
        _list.GetOrLoadAsync(AllFeeds, _ => load(), ct);
}

public sealed class PublicFeedListHandler(
    IFeedCatalog catalog, FeedDirectory feeds, FeedStatusHandler status, PublicFeedListCache cache, TimeProvider clock)
{
    public Task<PublicFeedList> HandleAsync(CancellationToken ct) => cache.GetOrLoadAsync(BuildAsync, ct);

    private async Task<PublicFeedList> BuildAsync()
    {
        var orgs = (await catalog.ListOrgsAsync(CancellationToken.None)).ToDictionary(o => o.OrgId);
        var listed = new List<PublicFeed>();
        foreach (var feed in await feeds.ListAsync(CancellationToken.None))
        {
            if (!feed.Enabled || feed.ActiveVersionId is null || !orgs.TryGetValue(feed.OrgId, out var org)) continue;
            var realtime = await status.HandleAsync(feed.Slug, CancellationToken.None);
            listed.Add(new PublicFeed(feed.Slug, feed.Name, org, feed.Timezone, feed.ServiceStartDate, feed.ServiceEndDate,
                realtime.Status, realtime.LastRealtimeAt));
        }
        return new PublicFeedList(clock.GetUtcNow(), [.. listed
            .OrderBy(f => f.Org.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase)]);
    }
}
