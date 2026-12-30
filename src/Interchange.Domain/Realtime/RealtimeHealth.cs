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

namespace Interchange.Domain.Realtime;

public enum RealtimeStatus
{
    Ok,
    Stale,
    Down,
    None,
}

public static class RealtimeHealth
{
    public static RealtimeStatus Evaluate(
        DateTimeOffset? headerTimestamp,
        DateTimeOffset? lastSuccessAt,
        TimeSpan pollInterval,
        TimeSpan stalenessThreshold,
        DateTimeOffset now)
    {
        var allowance = stalenessThreshold + pollInterval;
        if (lastSuccessAt is not { } success || now - success > allowance) return RealtimeStatus.Down;
        if (headerTimestamp is not { } header) return RealtimeStatus.Stale;
        var age = header > now ? TimeSpan.Zero : now - header;
        return age > allowance ? RealtimeStatus.Stale : RealtimeStatus.Ok;
    }

    public static RealtimeStatus Combine(IReadOnlyCollection<RealtimeStatus> sourceStatuses)
    {
        ArgumentNullException.ThrowIfNull(sourceStatuses);
        if (sourceStatuses.Count == 0) return RealtimeStatus.None;
        if (sourceStatuses.All(s => s == RealtimeStatus.Ok)) return RealtimeStatus.Ok;
        if (sourceStatuses.All(s => s == RealtimeStatus.Down)) return RealtimeStatus.Down;
        return RealtimeStatus.Stale;
    }
}
