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
using Interchange.Domain.Schedule.Timetable;

namespace Interchange.Domain.Schedule;

public sealed record VersionActivationRecord(FeedVersionId VersionId, DateTimeOffset ActivatedAt);

public readonly record struct ServiceDayVersion(ServiceDay Day, FeedVersionId Version);

public static class ServiceDayVersionPolicy
{
    public static FeedVersionId? VersionFor(
        ServiceDay day, RefreshMode mode, FeedVersionId? activeVersion, IReadOnlyCollection<VersionActivationRecord> activations)
    {
        ArgumentNullException.ThrowIfNull(activations);
        return activeVersion is { } active ? Serving(day, mode, active, activations) : null;
    }

    public static IReadOnlyList<ServiceDayVersion> VersionsFor(
        IEnumerable<ServiceDay> days, RefreshMode mode, FeedVersionId activeVersion, IReadOnlyCollection<VersionActivationRecord> activations)
    {
        ArgumentNullException.ThrowIfNull(days);
        ArgumentNullException.ThrowIfNull(activations);
        return [.. days.Select(day => new ServiceDayVersion(day, Serving(day, mode, activeVersion, activations)))];
    }

    public static IReadOnlyList<ServiceDayVersion> VersionsAround(
        DateTimeOffset now, TimeZoneInfo? zone, RefreshMode mode, FeedVersionId activeVersion,
        IReadOnlyCollection<VersionActivationRecord> activations) =>
        zone is null
            ? [.. ServiceDay.Around(now, TimeZoneInfo.Utc).Select(day => new ServiceDayVersion(day, activeVersion))]
            : VersionsFor(ServiceDay.Around(now, zone), mode, activeVersion, activations);

    private static FeedVersionId Serving(
        ServiceDay day, RefreshMode mode, FeedVersionId activeVersion, IReadOnlyCollection<VersionActivationRecord> activations)
    {
        switch (mode)
        {
            case RefreshMode.Manual:
                return activeVersion;
            case RefreshMode.Interval:
                VersionActivationRecord? pinned = null;
                foreach (var activation in activations)
                {
                    if (activation.ActivatedAt <= day.Anchor && IsLater(activation, pinned)) pinned = activation;
                }
                return pinned?.VersionId ?? activeVersion;
            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, "Use a known refresh mode.");
        }
    }

    public static IReadOnlySet<FeedVersionId> VersionsToRetain(
        RefreshMode mode,
        FeedVersionId? activeVersion,
        IReadOnlyCollection<VersionActivationRecord> activations,
        DateTimeOffset now,
        TimeZoneInfo zone,
        ServiceTime latestServiceTime)
    {
        ArgumentNullException.ThrowIfNull(activations);
        ArgumentNullException.ThrowIfNull(zone);

        var keep = new HashSet<FeedVersionId>();
        if (activeVersion is not { } active) return keep;

        keep.Add(active);
        if (PreviousOf(active, activations) is { } previous) keep.Add(previous);

        switch (mode)
        {
            case RefreshMode.Manual:
                break;
            case RefreshMode.Interval:
                foreach (var day in ServiceDay.InPlay(now, now, zone, latestServiceTime))
                {
                    if (VersionFor(day, mode, active, activations) is { } pinned) keep.Add(pinned);
                }
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, "Use a known refresh mode.");
        }

        return keep;
    }

    private static FeedVersionId? PreviousOf(FeedVersionId active, IReadOnlyCollection<VersionActivationRecord> activations)
    {
        VersionActivationRecord? own = null;
        foreach (var activation in activations)
        {
            if (activation.VersionId == active && IsLater(activation, own)) own = activation;
        }

        VersionActivationRecord? previous = null;
        foreach (var activation in activations)
        {
            if (activation.VersionId == active) continue;
            if (own is not null && activation.ActivatedAt >= own.ActivatedAt) continue;
            if (IsLater(activation, previous)) previous = activation;
        }
        return previous?.VersionId;
    }

    private static bool IsLater(VersionActivationRecord candidate, VersionActivationRecord? current) =>
        current is null
        || candidate.ActivatedAt > current.ActivatedAt
        || (candidate.ActivatedAt == current.ActivatedAt && candidate.VersionId.Value > current.VersionId.Value);
}
