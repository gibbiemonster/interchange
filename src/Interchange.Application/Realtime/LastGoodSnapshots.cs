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

using System.Collections.Concurrent;
using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;

namespace Interchange.Application.Realtime;

internal sealed record LastGoodSnapshot(RtFeedSnapshot Snapshot, DateTimeOffset ReceivedAt);

public sealed class LastGoodSnapshots
{
    private readonly ConcurrentDictionary<RealtimeSourceId, LastGoodSnapshot> _snapshots = new();

    internal void Remember(RealtimeSourceId sourceId, LastGoodSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _snapshots[sourceId] = snapshot;
    }

    internal LastGoodSnapshot? Get(RealtimeSourceId sourceId) => _snapshots.GetValueOrDefault(sourceId);

    public void Forget(RealtimeSourceId sourceId) => _snapshots.TryRemove(sourceId, out _);
}
