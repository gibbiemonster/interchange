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

using Interchange.Domain.Schedule.Timetable;

namespace Interchange.Domain.Realtime;

public sealed record CandidateServiceDay(
    DateOnly ServiceDate,
    DateTimeOffset Anchor,
    StaticTripIndex Index,
    IReadOnlySet<string> ActiveServiceIds);

public enum TripMatchOutcome
{
    Matched,

    Added,

    Unmatched,
}

public sealed record TripMatch(
    TripMatchOutcome Outcome,
    TripInstanceKey? Key,
    CandidateServiceDay? Day,
    StaticTrip? Trip,
    StopPattern? Pattern,
    string? UnmatchedReason);

public static class TripMatchReasons
{
    public const string NoTripIdOrFallback = "no_trip_id_or_fallback";
    public const string UnknownTrip = "unknown_trip";
    public const string StartDateNotServed = "start_date_not_served";
    public const string ServiceNotActive = "service_not_active";
    public const string FrequencyWithoutStartTime = "frequency_without_start_time";
    public const string AmbiguousFallback = "ambiguous_fallback";
    public const string AddedWithoutTripId = "added_without_trip_id";
    public const string DuplicatedWithoutStart = "duplicated_without_start";
    public const string NoPattern = "no_pattern";
}

public static class TripMatcher
{
    public static TripMatch Match(RtTripDescriptor descriptor, IReadOnlyList<CandidateServiceDay> days, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(days);
        var tripId = string.IsNullOrWhiteSpace(descriptor.TripId) ? null : descriptor.TripId;

        switch (descriptor.ScheduleRelationship)
        {
            case RtTripScheduleRelationship.Added or RtTripScheduleRelationship.New:
                return MatchAdded(descriptor, tripId, days, now);
            case RtTripScheduleRelationship.Duplicated:
                return MatchDuplicated(descriptor, tripId, days);
        }

        if (tripId is not null && days.Any(d => d.Index.Trip(tripId) is not null))
            return MatchByTripId(descriptor, tripId, days, now);

        return MatchByFallback(descriptor, tripId, days, now);
    }

    private static TripMatch MatchAdded(RtTripDescriptor descriptor, string? tripId, IReadOnlyList<CandidateServiceDay> days, DateTimeOffset now)
    {
        if (tripId is null) return Unmatched(TripMatchReasons.AddedWithoutTripId);
        var day = descriptor.StartDate is { } date ? DayOf(days, date) : Today(days, now);
        return day is null
            ? Unmatched(TripMatchReasons.StartDateNotServed)
            : new TripMatch(TripMatchOutcome.Added, new TripInstanceKey(day.ServiceDate, tripId), day, null, null, null);
    }

    private static TripMatch MatchDuplicated(RtTripDescriptor descriptor, string? tripId, IReadOnlyList<CandidateServiceDay> days)
    {
        if (descriptor.StartDate is not { } date || descriptor.StartTime is not { } start)
            return Unmatched(TripMatchReasons.DuplicatedWithoutStart);
        var day = DayOf(days, date);
        if (day is null) return Unmatched(TripMatchReasons.StartDateNotServed);
        var template = tripId is null ? null : day.Index.Trip(tripId);
        if (template is null) return Unmatched(TripMatchReasons.UnknownTrip);
        var pattern = day.Index.Pattern(template.TripId);
        if (pattern?.FirstTime is null) return Unmatched(TripMatchReasons.NoPattern);
        return new TripMatch(TripMatchOutcome.Matched, new TripInstanceKey(date, template.TripId, start), day, template, pattern.ShiftTo(start), null);
    }

    private static TripMatch MatchByTripId(RtTripDescriptor descriptor, string tripId, IReadOnlyList<CandidateServiceDay> days, DateTimeOffset now)
    {
        var candidates = days.Where(d => d.Index.Trip(tripId) is not null).ToList();
        if (descriptor.StartDate is { } date)
        {
            candidates = [.. candidates.Where(d => d.ServiceDate == date)];
            if (candidates.Count == 0) return Unmatched(TripMatchReasons.StartDateNotServed);
        }
        else
        {
            candidates = [.. candidates.Where(d => d.ActiveServiceIds.Contains(d.Index.Trip(tripId)!.ServiceId))];
            if (candidates.Count == 0) return Unmatched(TripMatchReasons.ServiceNotActive);
        }

        var bound = new List<TripMatch>(candidates.Count);
        string? firstFailure = null;
        foreach (var day in candidates)
        {
            var result = Bind(day, day.Index.Trip(tripId)!, descriptor.StartTime);
            if (result.Outcome == TripMatchOutcome.Matched) bound.Add(result);
            else firstFailure ??= result.UnmatchedReason;
        }

        return bound.Count == 0 ? Unmatched(firstFailure!) : Nearest(bound, now);
    }

    private static TripMatch MatchByFallback(RtTripDescriptor descriptor, string? tripId, IReadOnlyList<CandidateServiceDay> days, DateTimeOffset now)
    {
        var none = tripId is null ? TripMatchReasons.NoTripIdOrFallback : TripMatchReasons.UnknownTrip;
        if (string.IsNullOrWhiteSpace(descriptor.RouteId) || descriptor.StartTime is not { } start) return Unmatched(none);

        var fits = new List<TripMatch>();
        foreach (var day in days)
        {
            if (descriptor.StartDate is { } date && day.ServiceDate != date) continue;
            foreach (var trip in day.Index.TripsOnRoute(descriptor.RouteId))
            {
                if (!day.ActiveServiceIds.Contains(trip.ServiceId)) continue;
                if (descriptor.DirectionId is { } direction && trip.DirectionId != direction) continue;
                if (!StartFits(day.Index, trip, start)) continue;
                var bound = Bind(day, trip, start);
                if (bound.Outcome == TripMatchOutcome.Matched) fits.Add(bound);
            }
        }

        if (fits.Count == 0) return Unmatched(TripMatchReasons.UnknownTrip);
        var chosen = Nearest(fits, now);
        return fits.Count(f => f.Day!.ServiceDate == chosen.Day!.ServiceDate) > 1
            ? Unmatched(TripMatchReasons.AmbiguousFallback)
            : chosen;
    }

    private static bool StartFits(StaticTripIndex index, StaticTrip trip, ServiceTime start)
    {
        if (!trip.IsFrequencyBased) return index.Pattern(trip.TripId)?.FirstTime == start;
        foreach (var window in trip.Frequencies)
        {
            if (!window.Contains(start)) continue;
            if (!window.ExactTimes || (start.TotalSeconds - window.Start.TotalSeconds) % window.HeadwaySeconds == 0) return true;
        }
        return false;
    }

    private static TripMatch Bind(CandidateServiceDay day, StaticTrip trip, ServiceTime? startTime)
    {
        var pattern = day.Index.Pattern(trip.TripId);
        if (trip.IsFrequencyBased)
        {
            if (startTime is not { } start) return Unmatched(TripMatchReasons.FrequencyWithoutStartTime);
            if (pattern?.FirstTime is null) return Unmatched(TripMatchReasons.NoPattern);
            return new TripMatch(TripMatchOutcome.Matched, new TripInstanceKey(day.ServiceDate, trip.TripId, start), day, trip, pattern.ShiftTo(start), null);
        }

        if (pattern is null) return Unmatched(TripMatchReasons.NoPattern);
        return new TripMatch(TripMatchOutcome.Matched, new TripInstanceKey(day.ServiceDate, trip.TripId), day, trip, pattern, null);
    }

    private static TripMatch Nearest(IReadOnlyList<TripMatch> matches, DateTimeOffset now)
    {
        var best = matches[0];
        var bestDistance = SpanDistance(best, now);
        for (var i = 1; i < matches.Count; i++)
        {
            var distance = SpanDistance(matches[i], now);
            if (distance < bestDistance || (distance == bestDistance && matches[i].Day!.ServiceDate > best.Day!.ServiceDate))
            {
                best = matches[i];
                bestDistance = distance;
            }
        }
        return best;
    }

    private static TimeSpan SpanDistance(TripMatch match, DateTimeOffset now)
    {
        var pattern = match.Pattern!;
        if (pattern.FirstTime is not { } first || pattern.LastTime is not { } last) return TimeSpan.MaxValue;
        var anchor = match.Day!.Anchor;
        return new TimeWindow(anchor.AddSeconds(first.TotalSeconds), anchor.AddSeconds(last.TotalSeconds)).DistanceFrom(now);
    }

    private static CandidateServiceDay? DayOf(IReadOnlyList<CandidateServiceDay> days, DateOnly date) =>
        days.FirstOrDefault(d => d.ServiceDate == date);

    private static CandidateServiceDay? Today(IReadOnlyList<CandidateServiceDay> days, DateTimeOffset now) =>
        days.Where(d => d.Anchor <= now).OrderBy(d => d.Anchor).LastOrDefault();

    private static TripMatch Unmatched(string reason) => new(TripMatchOutcome.Unmatched, null, null, null, null, reason);
}
