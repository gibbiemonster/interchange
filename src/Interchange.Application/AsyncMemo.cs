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

namespace Interchange.Application;

public sealed class AsyncMemo<TKey, TValue>(TimeSpan? lifetime = null, int? capacity = null, TimeProvider? clock = null)
    where TKey : notnull
{
    private readonly Lock _gate = new();
    private readonly Dictionary<TKey, Entry> _entries = [];
    private readonly Queue<TKey> _insertionOrder = new();
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public async Task<TValue> GetOrLoadAsync(TKey key, Func<TKey, Task<TValue>> load, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(load);
        var entry = EntryFor(key, load);
        var task = entry.Load.Value;
        try
        {
            return await task.WaitAsync(ct);
        }
        catch when (task.IsFaulted || task.IsCanceled)
        {
            Remove(key, entry);
            throw;
        }
    }

    public bool Evict(TKey key)
    {
        lock (_gate) return _entries.Remove(key);
    }

    private Entry EntryFor(TKey key, Func<TKey, Task<TValue>> load)
    {
        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            if (_entries.TryGetValue(key, out var cached) && !cached.IsStale(now)) return cached;

            var entry = new Entry(new Lazy<Task<TValue>>(() => StartAsync(load, key)), lifetime is { } span ? now + span : DateTimeOffset.MaxValue);
            if (cached is null && capacity is not null) _insertionOrder.Enqueue(key);
            _entries[key] = entry;
            TrimToCapacity();
            return entry;
        }
    }

    private void Remove(TKey key, Entry entry)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var current) && ReferenceEquals(current, entry)) _entries.Remove(key);
        }
    }

    private void TrimToCapacity()
    {
        while (capacity is { } max && _entries.Count > max && _insertionOrder.TryDequeue(out var oldest)) _entries.Remove(oldest);
    }

    private static async Task<TValue> StartAsync(Func<TKey, Task<TValue>> load, TKey key) => await load(key);

    private sealed record Entry(Lazy<Task<TValue>> Load, DateTimeOffset Expires)
    {
        public bool IsStale(DateTimeOffset now) =>
            Expires <= now || (Load.IsValueCreated && (Load.Value.IsFaulted || Load.Value.IsCanceled));
    }
}
