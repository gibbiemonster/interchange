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
using Interchange.Application.Realtime;
using Interchange.Application.Registry;
using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;

namespace Interchange.Ingest.Realtime;

internal sealed class FeedPollLoop : IAsyncDisposable
{
    private static readonly TimeSpan LeaseReleaseTimeout = TimeSpan.FromSeconds(5);

    private readonly IServiceScopeFactory _scopes;
    private readonly IFeedLease _leases;
    private readonly TimetableWarmUp _warmUp;
    private readonly RealtimeIngestMetrics _metrics;
    private readonly RealtimeIngestOptions _options;
    private readonly TimeProvider _clock;
    private readonly ILogger _logger;
    private readonly CancellationTokenSource _stop = new();
    private readonly PeriodicTimer _timer;
    private volatile IReadOnlyList<RealtimeSourceSummary> _sources;
    private volatile IReadOnlySet<FeedVersionId> _versionsInPlay;
    private IReadOnlySet<FeedVersionId> _warm = new HashSet<FeedVersionId>();
    private Task _run = Task.CompletedTask;
    private RealtimeLease? _lease;
    private int _polls;

    internal FeedPollLoop(
        FeedSlug feed,
        IReadOnlyList<RealtimeSourceSummary> sources,
        IReadOnlySet<FeedVersionId> versionsInPlay,
        IServiceScopeFactory scopes,
        IFeedLease leases,
        TimetableWarmUp warmUp,
        RealtimeIngestMetrics metrics,
        RealtimeIngestOptions options,
        TimeProvider clock,
        ILogger logger)
    {
        Feed = feed;
        _sources = Require(sources);
        _versionsInPlay = versionsInPlay;
        _scopes = scopes;
        _leases = leases;
        _warmUp = warmUp;
        _metrics = metrics;
        _options = options;
        _clock = clock;
        _logger = logger;
        _timer = new PeriodicTimer(Tick, clock);
    }

    public FeedSlug Feed { get; }

    public IReadOnlyList<RealtimeSourceSummary> Sources => _sources;

    public IReadOnlySet<FeedVersionId> VersionsInPlay => _versionsInPlay;

    public TimeSpan Tick => RealtimeSourceSchedule.Tick(_sources.Select(s => s.PollInterval));

    public int Polls => Volatile.Read(ref _polls);

    internal void Start() => _run = Task.Run(() => RunAsync(_stop.Token));

    public void Update(IReadOnlyList<RealtimeSourceSummary> sources, IReadOnlySet<FeedVersionId> versionsInPlay)
    {
        _sources = Require(sources);
        _versionsInPlay = versionsInPlay;
        if (_timer.Period != Tick) _timer.Period = Tick;
    }

    private static IReadOnlyList<RealtimeSourceSummary> Require(IReadOnlyList<RealtimeSourceSummary> sources) =>
        sources.Count > 0 ? sources : throw new ArgumentException("Pass at least one source to the poll loop.", nameof(sources));

    private async Task RunAsync(CancellationToken ct)
    {
        var failures = 0;
        var backoffUntil = DateTimeOffset.MinValue;
        _logger.LogInformation("Start realtime polling of feed {Feed} (tick {Tick})", Feed, Tick);
        try
        {
            do
            {
                if (_clock.GetUtcNow() < backoffUntil) continue;
                try
                {
                    await WarmAsync(ct);
                    if (!await PollIfLeaseHeldAsync(ct)) continue;
                    failures = 0;
                    backoffUntil = DateTimeOffset.MinValue;
                }
                catch (LeaseLostException ex)
                {
                    _logger.LogWarning("Re-acquire the lease for feed {Feed} ({Reason})", Feed, ex.Message);
                    await DropLeaseAsync();
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    failures++;
                    backoffUntil = BackOff(failures, ex);
                }
            }
            while (await _timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        finally
        {
            await DropLeaseAsync();
            _logger.LogInformation("Stop realtime polling of feed {Feed}", Feed);
        }
    }

    /// <summary>Outside the poll's own time limit, and before taking the lease, so whoever holds it can poll straight away.</summary>
    private async Task WarmAsync(CancellationToken ct)
    {
        var wanted = _versionsInPlay;
        if (wanted.IsSubsetOf(_warm)) return;
        await _warmUp.LoadAsync(wanted.Except(_warm), ct);
        _warm = wanted;
    }

    private async Task<bool> PollIfLeaseHeldAsync(CancellationToken ct)
    {
        if (!await HoldLeaseAsync(ct)) return false;

        var tick = Tick;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(tick < _options.MaxPollTimeout ? tick : _options.MaxPollTimeout);
        var started = Stopwatch.GetTimestamp();
        Interlocked.Increment(ref _polls);
        var result = await PollOnceAsync(timeout.Token);
        RecordMetrics(result, started);
        return true;
    }

    private void RecordMetrics(PollFeedRealtimeResult result, long started)
    {
        _metrics.RecordDuration(Feed.Value, Stopwatch.GetElapsedTime(started));
        foreach (var error in result.SourceErrors) _metrics.RecordError(Feed.Value, error.SourceId.ToString());
        if (result.Generation is not null) _metrics.RecordNewestHeader(Feed.Value, result.LatestHeaderTimestamp);
    }

    private DateTimeOffset BackOff(int failures, Exception ex)
    {
        var delay = PollBackoff.After(failures, _options.BackoffBase, _options.BackoffCap);
        _metrics.RecordError(Feed.Value, RealtimeIngestMetrics.WholePoll);
        _logger.LogError(ex, "Realtime poll of feed {Feed} failed ({Failures} in a row); back off for {Delay}", Feed, failures, delay);
        return _clock.GetUtcNow() + delay;
    }

    private async Task<bool> HoldLeaseAsync(CancellationToken ct)
    {
        var ttl = LeaseTtl();
        if (_lease is { } held)
        {
            if (await _leases.RenewAsync(held, ttl, ct)) return true;
            _logger.LogWarning("Stop polling feed {Feed} after losing the realtime lease, until it is re-acquired", Feed);
            _lease = null;
            return false;
        }
        _lease = await _leases.TryAcquireAsync(Feed, ttl, ct);
        if (_lease is not null) _logger.LogInformation("Acquire the realtime lease for feed {Feed}", Feed);
        return _lease is not null;
    }

    private TimeSpan LeaseTtl()
    {
        var threeTicks = Tick * 3;
        return threeTicks > _options.MinLeaseTtl ? threeTicks : _options.MinLeaseTtl;
    }

    private async Task<PollFeedRealtimeResult> PollOnceAsync(CancellationToken ct)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<PollFeedRealtimeHandler>();
        return await handler.HandleAsync(new PollFeedRealtime(Feed, _lease!), ct);
    }

    private async Task DropLeaseAsync()
    {
        if (_lease is not { } lease) return;
        _lease = null;
        try
        {
            using var timeout = new CancellationTokenSource(LeaseReleaseTimeout, _clock);
            await _leases.ReleaseAsync(lease, timeout.Token);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Check why the realtime lease for feed {Feed} was not released", Feed);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        try { await _run; }
        catch (OperationCanceledException) { }
        _timer.Dispose();
        _stop.Dispose();
        _metrics.Forget(Feed.Value);
    }
}
