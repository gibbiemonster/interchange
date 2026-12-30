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
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Timetable;

namespace Interchange.Application.Query;

public sealed record FeedContext(FeedSummaryRow Feed, TimeZoneInfo Zone);

public sealed class FeedDirectory(IFeedCatalog catalog, TimeProvider clock)
{
    internal static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

    private const string AllFeeds = "all";

    private readonly AsyncMemo<string, Directory> _directory = new(CacheDuration, clock: clock);
    private readonly AsyncMemo<FeedId, IReadOnlyList<VersionActivationRecord>> _activations = new(CacheDuration, clock: clock);

    public async Task<IReadOnlyList<FeedSummaryRow>> ListAsync(CancellationToken ct) => (await LoadAsync(ct)).Listed;

    public async Task<FeedSummaryRow?> FindAsync(FeedSlug feed, CancellationToken ct) =>
        (await LoadAsync(ct)).Feeds.GetValueOrDefault(feed);

    public async Task<FeedContext?> GetAsync(FeedSlug feed, CancellationToken ct) =>
        (await LoadAsync(ct)).Contexts.GetValueOrDefault(feed);

    internal Task<IReadOnlyList<VersionActivationRecord>> GetActivationsAsync(FeedContext context, CancellationToken ct) =>
        context.Feed.RefreshMode == RefreshMode.Interval
            ? GetRetainedActivationsAsync(context, ct)
            : Task.FromResult<IReadOnlyList<VersionActivationRecord>>([]);

    internal Task<IReadOnlyList<VersionActivationRecord>> GetRetainedActivationsAsync(FeedContext context, CancellationToken ct) =>
        _activations.GetOrLoadAsync(context.Feed.FeedId, feed => catalog.GetVersionActivationsAsync(feed, CancellationToken.None), ct);

    private Task<Directory> LoadAsync(CancellationToken ct) => _directory.GetOrLoadAsync(AllFeeds, _ => BuildAsync(), ct);

    private async Task<Directory> BuildAsync()
    {
        var feeds = await catalog.ListFeedsAsync(CancellationToken.None);
        var contexts = new Dictionary<FeedSlug, FeedContext>();
        foreach (var feed in feeds)
        {
            if (!feed.Enabled || feed.ActiveVersionId is null || !FeedTimeZone.TryResolve(feed.Timezone, out var zone)) continue;
            contexts[feed.Slug] = new FeedContext(feed, zone);
        }
        return new Directory(feeds, feeds.ToDictionary(f => f.Slug), contexts);
    }

    private sealed record Directory(
        IReadOnlyList<FeedSummaryRow> Listed, IReadOnlyDictionary<FeedSlug, FeedSummaryRow> Feeds, IReadOnlyDictionary<FeedSlug, FeedContext> Contexts);
}
