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

public sealed record RtTimeRange(DateTimeOffset? Start, DateTimeOffset? End)
{
    public bool Contains(DateTimeOffset instant) =>
        (Start is not { } start || start <= instant) && (End is not { } end || instant < end);
}

public sealed record RtTranslation(string Text, string? Language);

public sealed record RtTranslatedString(IReadOnlyList<RtTranslation> Translations)
{
    public string? Best(string? language)
    {
        if (Translations.Count == 0) return null;
        if (!string.IsNullOrWhiteSpace(language))
        {
            foreach (var t in Translations)
                if (string.Equals(t.Language, language, StringComparison.OrdinalIgnoreCase)) return t.Text;

            var primary = PrimarySubtag(language);
            foreach (var t in Translations)
                if (!string.IsNullOrWhiteSpace(t.Language)
                    && PrimarySubtag(t.Language).Equals(primary, StringComparison.OrdinalIgnoreCase)) return t.Text;
        }

        foreach (var t in Translations)
            if (string.IsNullOrWhiteSpace(t.Language)) return t.Text;

        return Translations[0].Text;
    }

    private static ReadOnlySpan<char> PrimarySubtag(string language)
    {
        var span = language.AsSpan().Trim();
        var dash = span.IndexOfAny('-', '_');
        return dash < 0 ? span : span[..dash];
    }
}

public sealed record RtInformedEntity(
    string? AgencyId,
    string? RouteId,
    int? RouteType,
    int? DirectionId,
    RtTripDescriptor? Trip,
    string? StopId);

public sealed record RtAlert(
    string Id,
    IReadOnlyList<RtTimeRange> ActivePeriods,
    IReadOnlyList<RtInformedEntity> InformedEntities,
    RtAlertCause Cause,
    RtAlertEffect Effect,
    RtAlertSeverity Severity,
    RtTranslatedString? Url,
    RtTranslatedString? HeaderText,
    RtTranslatedString? DescriptionText,
    IReadOnlyDictionary<string, string> Extensions)
{
    public bool Informs(IReadOnlyCollection<string> routeIds, IReadOnlyCollection<string> stopIds, IReadOnlyCollection<string> tripIds)
    {
        ArgumentNullException.ThrowIfNull(routeIds);
        ArgumentNullException.ThrowIfNull(stopIds);
        ArgumentNullException.ThrowIfNull(tripIds);
        return InformedEntities.Any(e =>
            (e.RouteId is { } route && routeIds.Contains(route))
            || (e.StopId is { } stop && stopIds.Contains(stop))
            || (e.Trip?.TripId is { } trip && tripIds.Contains(trip)));
    }

    public bool IsActiveAt(DateTimeOffset instant)
    {
        if (ActivePeriods.Count == 0) return true;
        foreach (var period in ActivePeriods)
            if (period.Contains(instant)) return true;
        return false;
    }

    public bool HasEnded(DateTimeOffset instant)
    {
        if (ActivePeriods.Count == 0) return false;
        foreach (var period in ActivePeriods)
            if (period.End is not { } end || end > instant) return false;
        return true;
    }
}
