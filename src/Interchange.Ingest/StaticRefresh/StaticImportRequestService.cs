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

using System.Threading.Channels;
using Microsoft.Extensions.Options;
using Interchange.Application.Schedule;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;

namespace Interchange.Ingest.StaticRefresh;

internal sealed class StaticImportRequestService(
    IServiceScopeFactory scopes,
    IStaticImportQueue queue,
    ImportSlots slots,
    IOptions<StaticRefreshOptions> options,
    TimeProvider clock,
    ILogger<StaticImportRequestService> logger) : BackgroundService
{
    private readonly StaticRefreshOptions _options = options.Value;
    private readonly FeedFilter _filter = FeedFilter.From(options.Value.Feeds);
    private readonly Channel<bool> _wake = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    private readonly Lock _gate = new();
    private readonly Dictionary<FeedId, Task> _inFlight = [];
    private readonly Dictionary<FeedId, Hold> _holds = [];

    private readonly record struct Hold(DateTimeOffset Until, int Failures);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var listening = ListenAsync(stoppingToken);
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var nextHold = await DispatchAsync(stoppingToken);
                await WaitForWakeAsync(DelayUntil(nextHold), stoppingToken);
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

    private async Task ListenAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var _ in queue.ListenAsync(ct)) Wake();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Check why the import request listener stopped; requests are picked up at the next poll");
        }
    }

    private void Wake() => _wake.Writer.TryWrite(true);

    private async Task WaitForWakeAsync(TimeSpan delay, CancellationToken ct)
    {
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var woken = _wake.Reader.WaitToReadAsync(wait.Token).AsTask();
        var timer = Task.Delay(delay, clock, wait.Token);
        await Task.WhenAny(woken, timer);
        await wait.CancelAsync();
        while (_wake.Reader.TryRead(out _)) { }
        ct.ThrowIfCancellationRequested();
    }

    private TimeSpan DelayUntil(DateTimeOffset? nextHold)
    {
        var delay = (nextHold ?? DateTimeOffset.MaxValue) - clock.GetUtcNow();
        if (delay < TimeSpan.Zero) return TimeSpan.Zero;
        return delay > _options.RequestPollInterval ? _options.RequestPollInterval : delay;
    }

    private async Task<DateTimeOffset?> DispatchAsync(CancellationToken ct)
    {
        IReadOnlyList<PendingStaticImport> pending;
        try
        {
            pending = await queue.ListPendingAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Retry reading pending import requests at the next poll");
            return null;
        }

        var now = clock.GetUtcNow();
        DateTimeOffset? earliest = null;
        lock (_gate)
        {
            foreach (var request in pending.Where(p => _filter.Includes(p.Feed)).Select(p => p.Request).DistinctBy(r => r.FeedId))
            {
                if (_inFlight.ContainsKey(request.FeedId)) continue;
                if (_holds.TryGetValue(request.FeedId, out var hold) && hold.Until > now)
                {
                    if (earliest is null || hold.Until < earliest) earliest = hold.Until;
                    continue;
                }
                _inFlight[request.FeedId] = Task.Run(() => RunAsync(request, ct), CancellationToken.None);
            }
        }
        return earliest;
    }

    private async Task RunAsync(StaticImportRequest request, CancellationToken ct)
    {
        try
        {
            await slots.WaitAsync(ct);
            StaticImportRunOutcome outcome;
            try
            {
                outcome = await RunHandlerAsync(request, ct);
            }
            finally
            {
                slots.Release();
            }
            if (outcome == StaticImportRunOutcome.Busy) OnBusy(request);
            else lock (_gate) _holds.Remove(request.FeedId);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            await OnCrashAsync(request, ex);
        }
        finally
        {
            lock (_gate) _inFlight.Remove(request.FeedId);
            Wake();
        }
    }

    private void OnBusy(StaticImportRequest request)
    {
        var until = clock.GetUtcNow() + _options.BusyRetryDelay;
        lock (_gate) _holds[request.FeedId] = new Hold(until, 0);
        logger.LogInformation("Defer import request {Request} of feed {FeedId}: another import of the feed is running; retry at {Until:O}",
            request.Id, request.FeedId, until);
    }

    private async Task<StaticImportRunOutcome> RunHandlerAsync(StaticImportRequest request, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<RequestingActor>().ActFor(request.RequestedBy);
        return await scope.ServiceProvider.GetRequiredService<RunStaticImportRequestHandler>().HandleAsync(request, ct);
    }

    private async Task OnCrashAsync(StaticImportRequest request, Exception ex)
    {
        int failures;
        lock (_gate) failures = _holds.GetValueOrDefault(request.FeedId).Failures + 1;

        if (failures < _options.MaxRequestAttempts)
        {
            var until = clock.GetUtcNow() + _options.BusyRetryDelay * failures;
            lock (_gate) _holds[request.FeedId] = new Hold(until, failures);
            logger.LogError(ex, "Import request {Request} of feed {FeedId} failed ({Failures} in a row); retry at {Until:O}",
                request.Id, request.FeedId, failures, until);
            return;
        }

        logger.LogError(ex, "Drop import request {Request} of feed {FeedId}; it failed {Failures} times",
            request.Id, request.FeedId, failures);
        lock (_gate) _holds.Remove(request.FeedId);
        try
        {
            await queue.RemoveAsync(request.Id, CancellationToken.None);
        }
        catch (Exception removeError)
        {
            logger.LogError(removeError, "Check why import request {Request} could not be dropped", request.Id);
        }
    }
}
