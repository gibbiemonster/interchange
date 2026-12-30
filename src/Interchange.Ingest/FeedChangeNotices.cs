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
using Interchange.Application.Registry;
using Interchange.Domain.Registry;

namespace Interchange.Ingest;

internal sealed class FeedChangeNotices(IFeedChangeListener listener, TimeProvider clock, ILogger<FeedChangeNotices> logger)
{
    private readonly Channel<FeedSlug> _notices = Channel.CreateUnbounded<FeedSlug>(new UnboundedChannelOptions { SingleReader = true });

    public bool HasPending => _notices.Reader.TryPeek(out _);

    public async Task ListenAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var slug in listener.ListenAsync(ct)) _notices.Writer.TryWrite(slug);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Check why the feeds_changed listener stopped; changes are picked up at the next periodic re-read");
        }
    }

    public Task<bool> WaitAsync(CancellationToken ct) => _notices.Reader.WaitToReadAsync(ct).AsTask();

    public async Task<IReadOnlySet<FeedSlug>> DrainDebouncedAsync(TimeSpan debounce, CancellationToken ct)
    {
        await Task.Delay(debounce, clock, ct);
        var changed = new HashSet<FeedSlug>();
        while (_notices.Reader.TryRead(out var slug)) changed.Add(slug);
        return changed;
    }
}
