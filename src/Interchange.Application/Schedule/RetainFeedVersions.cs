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
using Interchange.Domain.Schedule.Timetable;
using Interchange.Domain.SharedKernel;

namespace Interchange.Application.Schedule;

public sealed class RetainFeedVersionsHandler(
    IFeedRepository feeds,
    IFeedVersionRepository versions,
    IScheduleStore scheduleStore,
    TimeProvider clock,
    ILogger<RetainFeedVersionsHandler> logger)
{
    internal async Task<IReadOnlyList<FeedVersionId>> HandleAsync(FeedId feedId, CancellationToken ct)
    {
        var dropped = new List<FeedVersionId>();
        try
        {
            var feed = await feeds.GetAsync(feedId, ct);
            if (feed?.ActiveVersionId is not { } activeId) return dropped;
            var all = await versions.ListByFeedAsync(feedId, ct);
            var timezone = all.FirstOrDefault(v => v.Id == activeId)?.Metadata?.Timezone;
            if (timezone is null)
            {
                logger.LogWarning("Feed {Feed}: skip retention; set a timezone on active version {Version}", feed.Slug, activeId);
                return dropped;
            }

            var victims = VersionRetentionPolicy.VersionsToDrop(feed.RefreshPolicy.Mode, activeId, all, clock.GetUtcNow(),
                FeedTimeZone.Resolve(timezone), ServiceDay.DefaultLatestServiceTime);
            foreach (var version in victims)
            {
                try
                {
                    version.Drop();
                    await versions.SaveAsync(version, ct);
                }
                catch (Exception ex) when (ex is ConcurrencyConflictException or DomainException)
                {
                    logger.LogInformation("Feed {Feed}: skip dropping version {Version}; it changed meanwhile ({Reason})", feed.Slug, version.Id, ex.Message);
                    continue;
                }

                try
                {
                    await scheduleStore.DropPartitionsAsync(version.Id, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    logger.LogError(ex, "Feed {Feed}: remove partitions of dropped version {Version}", feed.Slug, version.Id);
                }
                dropped.Add(version.Id);
            }
            if (dropped.Count > 0)
                logger.LogInformation("Feed {Feed}: record dropped versions {Versions}", feed.Slug, string.Join(", ", dropped));
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Feed {FeedId}: investigate failed retention; it runs again after the next activation", feedId);
        }
        return dropped;
    }
}
