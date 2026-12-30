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

using Microsoft.Extensions.Logging;
using Interchange.Application.Registry;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;

namespace Interchange.Application.Schedule;

public sealed record ActivateFeedVersion(FeedId FeedId, FeedVersionId VersionId);

public sealed record ActivationResult(FeedVersionId ActivatedVersionId, FeedVersionId? SupersededVersionId);

public sealed class ActivateFeedVersionHandler(
    IUnitOfWork unitOfWork,
    IFeedRepository feeds,
    IFeedVersionRepository versions,
    TimeProvider clock,
    ILogger<ActivateFeedVersionHandler> logger)
{
    internal async Task<ActivationResult> HandleAsync(ActivateFeedVersion command, CancellationToken ct)
    {
        await using var scope = await unitOfWork.BeginAsync(ct);

        var feed = await feeds.GetAsync(command.FeedId, ct)
            ?? throw new NotFoundException($"Check that feed {command.FeedId} exists.");
        var candidate = await versions.GetAsync(command.VersionId, ct)
            ?? throw new NotFoundException($"Check that feed version {command.VersionId} exists.");
        var current = feed.ActiveVersionId is { } activeId
            ? await versions.GetAsync(activeId, ct)
            : null;

        FeedVersionActivation.Activate(feed, candidate, current, clock.GetUtcNow());

        if (current is not null) await versions.SaveAsync(current, ct);
        await versions.SaveAsync(candidate, ct);
        await feeds.SaveAsync(feed, ct);
        await scope.CommitAsync(ct);

        foreach (var e in feed.PullEvents().OfType<FeedVersionActivated>())
        {
            logger.LogInformation("Feed {Feed}: record activation of version {Version}; superseded {Previous}",
                feed.Slug, e.ActivatedVersionId, e.SupersededVersionId?.ToString() ?? "none");
        }
        return new ActivationResult(candidate.Id, current?.Id);
    }
}
