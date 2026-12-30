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
using Interchange.Application.Registry;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;

namespace Interchange.Ingest.Realtime;

internal sealed class RealtimePollingService(
    IFeedCatalog catalog,
    FeedChangeNotices notices,
    FeedPollLoopFactory loopFactory,
    IStopPatternProvider patterns,
    CandidateServiceDays candidateDays,
    LastGoodSnapshots lastGood,
    IOptions<RealtimeIngestOptions> options,
    TimeProvider clock,
    ILogger<RealtimePollingService> logger) : BackgroundService
{
    private readonly Dictionary<FeedSlug, FeedPollLoop> _loops = [];
    private readonly RealtimeIngestOptions _options = options.Value;
    private readonly FeedFilter _filter = FeedFilter.From(options.Value.Feeds);

    public IReadOnlyCollection<FeedSlug> Feeds
    {
        get { lock (_loops) return [.. _loops.Keys]; }
    }

    public FeedPollLoop? LoopOf(FeedSlug feed)
    {
        lock (_loops) return _loops.GetValueOrDefault(feed);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var listening = notices.ListenAsync(stoppingToken);
        try
        {
            await ReconcileAsync(stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                using var wait = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                var notice = notices.WaitAsync(wait.Token);
                var reread = Task.Delay(_options.RereadInterval, clock, wait.Token);
                await Task.WhenAny(notice, reread);
                await wait.CancelAsync();
                if (stoppingToken.IsCancellationRequested) break;

                if (notice.IsCompletedSuccessfully && notice.Result)
                {
                    var changed = await notices.DrainDebouncedAsync(_options.ChangeDebounce, stoppingToken);
                    logger.LogInformation("Re-read the feed list after feeds_changed for {Feeds}", string.Join(", ", changed));
                }
                await ReconcileAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            await StopAllAsync();
            await listening;
        }
    }

    private async Task ReconcileAsync(CancellationToken ct)
    {
        try
        {
            var desired = await DesiredFeedsAsync(ct);

            List<FeedPollLoop> removed;
            lock (_loops) removed = [.. _loops.Values.Where(l => !desired.ContainsKey(l.Feed))];
            foreach (var loop in removed) await StopLoopAsync(loop);

            foreach (var feed in desired.Values)
            {
                var inPlay = await VersionsInPlayAsync(feed, ct);
                if (LoopOf(feed.Slug) is { } loop) RefreshLoop(loop, feed, inPlay);
                else StartLoop(feed, inPlay);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Keep the current loops; re-reading the realtime feed list failed");
        }
    }

    private async Task<Dictionary<FeedSlug, FeedSummaryRow>> DesiredFeedsAsync(CancellationToken ct) =>
        (await catalog.ListFeedsAsync(ct))
            .Where(f => f.Enabled && f.ActiveVersionId is not null && f.RealtimeSources.Count > 0 && _filter.Includes(f.Slug))
            .ToDictionary(f => f.Slug);

    private void StartLoop(FeedSummaryRow feed, IReadOnlySet<FeedVersionId> inPlay)
    {
        var loop = loopFactory.Start(feed.Slug, feed.RealtimeSources, inPlay);
        lock (_loops) _loops[feed.Slug] = loop;
    }

    private void RefreshLoop(FeedPollLoop loop, FeedSummaryRow feed, IReadOnlySet<FeedVersionId> inPlay)
    {
        foreach (var source in loop.Sources.Select(s => s.SourceId).Except(feed.RealtimeSources.Select(s => s.SourceId)))
            lastGood.Forget(source);
        foreach (var version in loop.VersionsInPlay.Except(inPlay)) patterns.Evict(version);
        loop.Update(feed.RealtimeSources, inPlay);
    }

    private async Task StopLoopAsync(FeedPollLoop loop)
    {
        lock (_loops) _loops.Remove(loop.Feed);
        await loop.DisposeAsync();
        foreach (var version in loop.VersionsInPlay) patterns.Evict(version);
        foreach (var source in loop.Sources) lastGood.Forget(source.SourceId);
        logger.LogInformation("Stop realtime polling of feed {Feed}", loop.Feed);
    }

    private async Task<IReadOnlySet<FeedVersionId>> VersionsInPlayAsync(FeedSummaryRow feed, CancellationToken ct)
    {
        var servedDays = await candidateDays.VersionsAroundAsync(
            feed.FeedId, feed.RefreshMode, feed.ActiveVersionId!.Value, feed.Timezone, clock.GetUtcNow(), ct);
        return servedDays.Select(d => d.Version).ToHashSet();
    }

    private async Task StopAllAsync()
    {
        FeedPollLoop[] loops;
        lock (_loops)
        {
            loops = [.. _loops.Values];
            _loops.Clear();
        }
        await Task.WhenAll(loops.Select(l => l.DisposeAsync().AsTask()));
    }
}
