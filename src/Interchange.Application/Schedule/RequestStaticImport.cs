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

namespace Interchange.Application.Schedule;

public sealed record RequestStaticRefresh(FeedId FeedId);

public sealed record RequestStaticUpload(FeedId FeedId, Stream Archive);

public sealed class RequestStaticImportHandler(
    IFeedRepository feeds,
    IContentStore contentStore,
    IStaticImportQueue queue,
    ICurrentActor actor,
    TimeProvider clock)
{
    public async Task HandleAsync(RequestStaticRefresh command, CancellationToken ct)
    {
        var feed = await GetFeedAsync(command.FeedId, ct);
        await queue.EnqueueAsync(StaticImportRequest.Refresh(feed, actor.Actor, clock.GetUtcNow()), ct);
    }

    public async Task HandleAsync(RequestStaticUpload command, CancellationToken ct)
    {
        var feed = await GetFeedAsync(command.FeedId, ct);
        ContentHash archive;
        await using (var stored = await contentStore.StoreAsync(command.Archive, ct)) archive = stored.Hash;
        await queue.EnqueueAsync(StaticImportRequest.Upload(feed, archive, actor.Actor, clock.GetUtcNow()), ct);
    }

    private async Task<Feed> GetFeedAsync(FeedId feedId, CancellationToken ct) =>
        await feeds.GetAsync(feedId, ct) ?? throw new NotFoundException($"Check that feed {feedId} exists.");
}
