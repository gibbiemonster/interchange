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

using Interchange.Application.Registry;
using Interchange.Application.Schedule;
using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Timetable;

namespace Interchange.Application.Realtime;

public sealed class CandidateServiceDays(IFeedCatalog catalog, IStopPatternProvider patterns, IServiceCalendarCache calendars)
{
    public async Task<IReadOnlyList<ServiceDayVersion>> VersionsAroundAsync(
        FeedId feedId, RefreshMode mode, FeedVersionId activeVersion, string? timezone, DateTimeOffset now, CancellationToken ct)
    {
        var zone = string.IsNullOrWhiteSpace(timezone) ? null : FeedTimeZone.Resolve(timezone);
        IReadOnlyList<VersionActivationRecord> activations = mode == RefreshMode.Manual || zone is null
            ? []
            : await catalog.GetVersionActivationsAsync(feedId, ct);
        return ServiceDayVersionPolicy.VersionsAround(now, zone, mode, activeVersion, activations);
    }

    public async Task<IReadOnlyList<CandidateServiceDay>> LoadAsync(
        FeedSlug feed, IReadOnlyList<ServiceDayVersion> servedDays, CancellationToken ct)
    {
        var candidates = new List<CandidateServiceDay>(servedDays.Count);
        foreach (var (day, version) in servedDays)
        {
            candidates.Add(new CandidateServiceDay(
                day.Date,
                day.Anchor,
                await patterns.GetAsync(version, ct),
                await calendars.GetActiveServiceIdsAsync(feed, version, day.Date, ct)));
        }
        return candidates;
    }
}
