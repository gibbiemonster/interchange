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

using Interchange.Domain.Quirks;
using Interchange.Domain.Registry;

namespace Interchange.Application.Registry;

public sealed record EditFeed(
    FeedId FeedId, long Version, string Name, StaticSource? StaticSource, RefreshPolicy RefreshPolicy, bool Enabled,
    TimeSpan StalenessThreshold, AgencyFilter AgencyFilter, FeedAuth Auth, ImportGateOverrides GateOverrides, QuirkSet? Quirks);

public sealed record RegisterFeed(OrgId OrgId, string Slug, string Name, StaticSource? StaticSource, RefreshPolicy RefreshPolicy);

public sealed class FeedCommands(
    IUnitOfWork unitOfWork, IFeedRepository feeds, IFeedSecretRepository secrets, IConcurrencyTokens tokens, IEnumerable<FeedQuirks> quirkSets)
{
    public async Task<FeedId> RegisterAsync(RegisterFeed command, CancellationToken ct)
    {
        var feed = Feed.Register(command.OrgId, FeedSlug.Create(command.Slug), command.Name, command.StaticSource, command.RefreshPolicy);
        await feeds.AddAsync(feed, ct);
        return feed.Id;
    }

    public Task EditAsync(EditFeed edit, CancellationToken ct) => ChangeAsync(edit.FeedId, feed =>
    {
        tokens.Expect(feed, edit.Version);
        FeedQuirks.EnsureKnown(quirkSets, edit.Quirks);
        feed.Rename(edit.Name);
        feed.ChangeStaticRefresh(edit.StaticSource, edit.RefreshPolicy);
        if (edit.Enabled) feed.Enable();
        else feed.Disable();
        feed.ChangeStalenessThreshold(edit.StalenessThreshold);
        feed.ChangeAgencyFilter(edit.AgencyFilter);
        feed.ChangeAuth(edit.Auth);
        feed.ChangeGateOverrides(edit.GateOverrides);
        feed.ChangeQuirks(edit.Quirks);
    }, ct);

    public Task AddRealtimeSourceAsync(FeedId feedId, RealtimeFeedKinds kinds, string url, TimeSpan pollInterval, CancellationToken ct) =>
        ChangeAsync(feedId, feed => feed.AddRealtimeSource(kinds, url, pollInterval), ct);

    public Task ReviseRealtimeSourceAsync(FeedId feedId, RealtimeSourceId id, RealtimeFeedKinds kinds, string url, TimeSpan pollInterval, CancellationToken ct) =>
        ChangeAsync(feedId, feed => feed.ReviseRealtimeSource(id, kinds, url, pollInterval), ct);

    public Task SetRealtimeSourceEnabledAsync(FeedId feedId, RealtimeSourceId id, bool enabled, CancellationToken ct) =>
        ChangeAsync(feedId, feed =>
        {
            if (enabled) feed.EnableRealtimeSource(id);
            else feed.DisableRealtimeSource(id);
        }, ct);

    public Task RemoveRealtimeSourceAsync(FeedId feedId, RealtimeSourceId id, CancellationToken ct) =>
        ChangeAsync(feedId, feed => feed.RemoveRealtimeSource(id), ct);

    public Task SetSecretAsync(FeedId feedId, FeedSecret secret, CancellationToken ct) =>
        InFeedAsync(feedId, () => secrets.SetAsync(feedId, secret, ct), ct);

    public Task DeleteSecretAsync(FeedId feedId, string name, CancellationToken ct) =>
        InFeedAsync(feedId, () => secrets.DeleteAsync(feedId, name, ct), ct);

    private Task ChangeAsync(FeedId feedId, Action<Feed> change, CancellationToken ct) =>
        InFeedAsync(feedId, feed =>
        {
            change(feed);
            return feeds.SaveAsync(feed, ct);
        }, ct);

    private Task InFeedAsync(FeedId feedId, Func<Task> work, CancellationToken ct) => InFeedAsync(feedId, _ => work(), ct);

    private async Task InFeedAsync(FeedId feedId, Func<Feed, Task> work, CancellationToken ct)
    {
        await using var scope = await unitOfWork.BeginAsync(ct);
        var feed = await feeds.GetAsync(feedId, ct) ?? throw new NotFoundException($"Check that feed {feedId} exists.");
        await work(feed);
        await scope.CommitAsync(ct);
    }
}
