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

using System.Diagnostics;
using System.Threading.Channels;
using Microsoft.Extensions.Options;
using Interchange.Application.Schedule;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;

namespace Interchange.Ingest.StaticRefresh;

internal sealed class StaticRefreshService : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IStaticFetchStateStore _states;
    private readonly FeedChangeNotices _notices;
    private readonly StaticRefreshMetrics _metrics;
    private readonly StaticRefreshOptions _options;
    private readonly TimeProvider _clock;
    private readonly ILogger<StaticRefreshService> _logger;
    private readonly FeedFilter _filter;
    private readonly ImportSlots _slots;
    private readonly Channel<FeedId> _completed = Channel.CreateUnbounded<FeedId>(new UnboundedChannelOptions { SingleReader = true });

    private readonly Lock _gate = new();
    private Dictionary<FeedId, ScheduledStaticFeed> _feeds = [];
    private readonly Dictionary<FeedId, Task> _inFlight = [];
    private readonly RefreshHolds _holds = new();
    private int _checks;

    public StaticRefreshService(
        IServiceScopeFactory scopes,
        IStaticFetchStateStore states,
        FeedChangeNotices notices,
        StaticRefreshMetrics metrics,
        ImportSlots slots,
        IOptions<StaticRefreshOptions> options,
        TimeProvider clock,
        ILogger<StaticRefreshService> logger)
    {
        _scopes = scopes;
        _states = states;
        _notices = notices;
        _metrics = metrics;
        _slots = slots;
        _options = options.Value;
        _clock = clock;
        _logger = logger;
        _filter = FeedFilter.From(_options.Feeds);
    }

    public IReadOnlyCollection<FeedSlug> Feeds
    {
        get { lock (_gate) return [.. _feeds.Values.Select(f => f.Slug)]; }
    }

    public int Checks => Volatile.Read(ref _checks);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var listening = _notices.ListenAsync(stoppingToken);
        try
        {
            await ReloadAsync(stoppingToken);
            var nextReread = _clock.GetUtcNow() + _options.RereadInterval;
            while (!stoppingToken.IsCancellationRequested)
            {
                var now = _clock.GetUtcNow();
                await WaitForWakeAsync(NextDelay(now, Dispatch(now, stoppingToken), nextReread), stoppingToken);
                if (stoppingToken.IsCancellationRequested) break;
                if (!await ShouldReloadAsync(nextReread, stoppingToken)) continue;

                await ReloadAsync(stoppingToken);
                nextReread = _clock.GetUtcNow() + _options.RereadInterval;
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            Task[] running;
            lock (_gate) running = [.. _inFlight.Values];
            await Task.WhenAll(running);
            await listening;
        }
    }

    private TimeSpan NextDelay(DateTimeOffset now, DateTimeOffset? nextDue, DateTimeOffset nextReread)
    {
        var wakeAt = nextDue is { } due && due <= nextReread ? due : nextReread;
        var delay = wakeAt - now;
        if (delay < TimeSpan.Zero) return TimeSpan.Zero;
        return delay > _options.RereadInterval ? _options.RereadInterval : delay;
    }

    private async Task WaitForWakeAsync(TimeSpan delay, CancellationToken ct)
    {
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var notice = _notices.WaitAsync(wait.Token);
        var finished = _completed.Reader.WaitToReadAsync(wait.Token).AsTask();
        var timer = Task.Delay(delay, _clock, wait.Token);
        await Task.WhenAny(notice, finished, timer);
        await wait.CancelAsync();
    }

    private async Task<bool> ShouldReloadAsync(DateTimeOffset nextReread, CancellationToken ct)
    {
        var reload = false;
        if (_notices.HasPending)
        {
            var changed = await _notices.DrainDebouncedAsync(_options.ChangeDebounce, ct);
            _logger.LogInformation("Re-read the static refresh schedule after feeds_changed for {Feeds}", string.Join(", ", changed));
            reload = true;
        }
        while (_completed.Reader.TryRead(out _)) reload = true;
        return reload || _clock.GetUtcNow() >= nextReread;
    }

    private DateTimeOffset? Dispatch(DateTimeOffset now, CancellationToken ct)
    {
        DateTimeOffset? earliest = null;
        lock (_gate)
        {
            foreach (var feed in _feeds.Values)
            {
                if (_inFlight.ContainsKey(feed.FeedId)) continue;
                if (StaticRefreshSchedule.NextDue(feed.FeedId, feed.RefreshPolicy, feed.State, now) is not { } due) continue;
                due = _holds.DueAfter(feed.FeedId, due);

                if (due <= now)
                {
                    _inFlight[feed.FeedId] = Task.Run(() => RefreshAsync(feed, ct), CancellationToken.None);
                }
                else if (earliest is null || due < earliest)
                {
                    earliest = due;
                }
            }
        }
        return earliest;
    }

    private async Task RefreshAsync(ScheduledStaticFeed feed, CancellationToken ct)
    {
        var outcome = StaticRefreshMetrics.Error;
        var started = Stopwatch.GetTimestamp();
        var canceled = false;
        try
        {
            await _slots.WaitAsync(ct);
            try
            {
                started = Stopwatch.GetTimestamp();
                outcome = Tag(await RunHandlerAsync(feed, ct));
            }
            finally
            {
                _slots.Release();
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            canceled = true;
        }
        catch (Exception ex)
        {
            RefreshHolds.Hold hold;
            lock (_gate) hold = _holds.OnCrash(feed.FeedId, feed.RefreshPolicy, _clock.GetUtcNow());
            _logger.LogError(ex, "Static refresh of feed {Feed} failed ({Failures} in a row); retry at {Until:O}",
                feed.Slug, hold.Failures, hold.Until);
        }
        finally
        {
            if (!canceled)
            {
                _metrics.RecordCheck(feed.Slug.Value, outcome, Stopwatch.GetElapsedTime(started));
                Interlocked.Increment(ref _checks);
            }
            lock (_gate) _inFlight.Remove(feed.FeedId);
            _completed.Writer.TryWrite(feed.FeedId);
        }
    }

    private async Task<StaticRefreshOutcome> RunHandlerAsync(ScheduledStaticFeed feed, CancellationToken ct)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<RefreshStaticFeedHandler>();
        var result = await handler.HandleAsync(new RefreshStaticFeed(feed.FeedId), ct);
        lock (_gate)
        {
            if (result.Outcome == StaticRefreshOutcome.Busy) _holds.OnBusy(feed.FeedId, _clock.GetUtcNow() + _options.BusyRetryDelay);
            else _holds.OnSettled(feed.FeedId);
            if (result.State is { } state && _feeds.TryGetValue(feed.FeedId, out var current))
                _feeds[feed.FeedId] = current with { State = state };
        }
        return result.Outcome;
    }

    private async Task ReloadAsync(CancellationToken ct)
    {
        try
        {
            var feeds = (await _states.ListScheduledAsync(ct))
                .Where(f => _filter.Includes(f.Slug))
                .ToDictionary(f => f.FeedId);
            lock (_gate)
            {
                var added = feeds.Keys.Except(_feeds.Keys).Select(id => feeds[id].Slug).ToArray();
                var removed = _feeds.Keys.Except(feeds.Keys).Select(id => _feeds[id].Slug).ToArray();
                _holds.RetainOnly(feeds.Keys);
                _feeds = feeds;
                if (added.Length > 0) _logger.LogInformation("Schedule static refresh for {Feeds}", string.Join(", ", added));
                if (removed.Length > 0) _logger.LogInformation("Remove {Feeds} from the static refresh schedule", string.Join(", ", removed));
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Keep the current static refresh schedule; re-reading it failed");
        }
    }

    private static string Tag(StaticRefreshOutcome outcome) => outcome switch
    {
        StaticRefreshOutcome.Imported => "imported",
        StaticRefreshOutcome.Unchanged => "unchanged",
        StaticRefreshOutcome.NotModified => "not_modified",
        StaticRefreshOutcome.FetchFailed => "fetch_failed",
        StaticRefreshOutcome.ImportFailed => "import_failed",
        StaticRefreshOutcome.Busy => "busy",
        StaticRefreshOutcome.NotDue => "not_due",
        StaticRefreshOutcome.NoSource => "no_source",
        _ => outcome.ToString(),
    };
}
