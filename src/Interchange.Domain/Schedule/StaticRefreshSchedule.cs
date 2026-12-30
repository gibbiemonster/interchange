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

using Interchange.Domain.Registry;

namespace Interchange.Domain.Schedule;

public static class StaticRefreshSchedule
{
    public static readonly TimeSpan BackoffCeiling = TimeSpan.FromHours(6);

    public static readonly TimeSpan MaxJitter = TimeSpan.FromMinutes(5);

    public const double JitterFraction = 0.1;

    public static DateTimeOffset? NextDue(
        FeedId feedId,
        RefreshPolicy policy,
        DateTimeOffset? lastCheckedAt,
        StaticFetchOutcome? lastOutcome,
        int consecutiveFailures,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (policy.Mode != RefreshMode.Interval || policy.Interval is not { } interval) return null;
        if (lastCheckedAt is not { } checkedAt) return now;
        var failures = lastOutcome is { } outcome && outcome.IsFailure() ? consecutiveFailures : 0;
        return checkedAt + Delay(interval, failures) + Jitter(feedId, interval);
    }

    public static DateTimeOffset? NextDue(FeedId feedId, RefreshPolicy policy, StaticFetchState? state, DateTimeOffset now) =>
        NextDue(feedId, policy, state?.LastCheckedAt, state?.LastOutcome, state?.ConsecutiveFailures ?? 0, now);

    public static bool IsDue(FeedId feedId, RefreshPolicy policy, StaticFetchState? state, DateTimeOffset now) =>
        NextDue(feedId, policy, state, now) is { } due && due <= now;

    public static TimeSpan Delay(TimeSpan interval, int consecutiveFailures)
    {
        if (interval <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(interval), interval, "Set the interval above zero.");
        if (consecutiveFailures <= 0) return interval;
        var cap = interval > BackoffCeiling ? interval : BackoffCeiling;
        var exponent = Math.Min(consecutiveFailures, 40);
        var ticks = interval.Ticks * Math.Pow(2, exponent);
        return ticks >= cap.Ticks ? cap : TimeSpan.FromTicks((long)ticks);
    }

    public static TimeSpan Jitter(FeedId feedId, TimeSpan interval)
    {
        var tenth = interval * JitterFraction;
        var span = tenth < MaxJitter ? tenth : MaxJitter;
        return TimeSpan.FromSeconds(Math.Floor(span.TotalSeconds * UnitFraction(feedId)));
    }

    private static double UnitFraction(FeedId feedId)
    {
        unchecked
        {
            var z = (ulong)feedId.Value + 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return (z >> 11) * (1.0 / (1UL << 53));
        }
    }
}
