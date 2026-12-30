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

public static class VersionRetentionPolicy
{
    public static IReadOnlyList<FeedVersion> VersionsToDrop(
        RefreshMode mode,
        FeedVersionId? activeVersion,
        IReadOnlyCollection<FeedVersion> versions,
        DateTimeOffset now,
        TimeZoneInfo zone,
        ServiceTime latestServiceTime)
    {
        ArgumentNullException.ThrowIfNull(versions);
        ArgumentNullException.ThrowIfNull(zone);
        if (activeVersion is not { } active) return [];

        var retain = ServiceDayVersionPolicy.VersionsToRetain(mode, active, Activations(versions), now, zone, latestServiceTime);
        return [.. versions
            .Where(v => !retain.Contains(v.Id))
            .Where(v => v.Status == FeedVersionStatus.Superseded
                        || (v.Status == FeedVersionStatus.Ready && v.Id.Value < active.Value))
            .OrderBy(v => v.Id.Value)];
    }

    public static IReadOnlyList<VersionActivationRecord> Activations(IEnumerable<FeedVersion> versions) =>
        [.. versions
            .Where(v => (v.Status is FeedVersionStatus.Active or FeedVersionStatus.Superseded) && v.ActivatedAt is not null)
            .OrderBy(v => v.ActivatedAt).ThenBy(v => v.Id.Value)
            .Select(v => new VersionActivationRecord(v.Id, v.ActivatedAt!.Value))];
}
