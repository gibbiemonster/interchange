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

using Interchange.Domain.Schedule.Import;

namespace Interchange.Domain.Schedule;

public static class VersionMetadataPolicy
{
    public static VersionMetadata Derive(ScheduleFacts facts, ImportIssueLog issues)
    {
        var timezone = DeriveTimezone(facts, issues);

        if (facts.FeedInfo.Count > 1)
        {
            issues.Record(IssueSeverity.Warning, GtfsIssueCodes.MultipleFeedInfoRows,
                $"Keep one row in feed_info.txt, got {facts.FeedInfo.Count}; the feed window spans all of them.",
                "feed_info.txt", occurrences: facts.FeedInfo.Count);
        }
        var feedStart = Min(facts.FeedInfo.Select(r => r.StartDate));
        var feedEnd = Max(facts.FeedInfo.Select(r => r.EndDate));

        var serviceStart = Min([facts.CalendarStart, facts.AddedDatesStart]);
        var serviceEnd = Max([facts.CalendarEnd, facts.AddedDatesEnd]);

        return new VersionMetadata(timezone, feedStart, feedEnd, serviceStart, serviceEnd);
    }

    private static string? DeriveTimezone(ScheduleFacts facts, ImportIssueLog issues)
    {
        var zones = facts.AgencyTimezones
            .Where(z => !string.IsNullOrWhiteSpace(z))
            .Select(z => z.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var lacking = facts.SomeAgencyLacksTimezone || facts.AgencyTimezones.Any(string.IsNullOrWhiteSpace);

        switch (zones.Length)
        {
            case 0:
                issues.Record(IssueSeverity.Error, GtfsIssueCodes.AgencyTimezoneMissing,
                    "Add agency_timezone to an agency in agency.txt; the version has no timezone.", "agency.txt", "agency_timezone");
                return null;
            case 1:
                if (lacking)
                {
                    issues.Record(IssueSeverity.Warning, GtfsIssueCodes.AgencyTimezoneMissing,
                        $"Add agency_timezone to every agency in agency.txt; using {zones[0]} from the others.", "agency.txt", "agency_timezone");
                }
                return zones[0];
            default:
                issues.Record(IssueSeverity.Warning, GtfsIssueCodes.AgencyTimezoneConflict,
                    $"Set one agency_timezone for all agencies in agency.txt, got {string.Join(", ", zones)}; using {zones[0]} from the first agency.",
                    "agency.txt", "agency_timezone", sample: zones[1]);
                return zones[0];
        }
    }

    private static DateOnly? Min(IEnumerable<DateOnly?> dates) => dates.Where(d => d.HasValue).Min();

    private static DateOnly? Max(IEnumerable<DateOnly?> dates) => dates.Where(d => d.HasValue).Max();
}
