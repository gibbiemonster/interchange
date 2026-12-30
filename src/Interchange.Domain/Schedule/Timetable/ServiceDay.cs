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

namespace Interchange.Domain.Schedule.Timetable;

public readonly record struct ServiceDay(DateOnly Date, DateTimeOffset Anchor)
{
    public static readonly ServiceTime DefaultLatestServiceTime = ServiceTime.FromSeconds(48 * 3600);

    private static readonly TimeOnly Noon = new(12, 0);

    public static ServiceDay For(DateOnly date, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var localNoon = date.ToDateTime(Noon, DateTimeKind.Unspecified);

        var offset = zone.IsInvalidTime(localNoon) || zone.IsAmbiguousTime(localNoon)
            ? zone.BaseUtcOffset
            : zone.GetUtcOffset(localNoon);

        var noonUtc = new DateTimeOffset(localNoon.Ticks - offset.Ticks, TimeSpan.Zero);
        return new ServiceDay(date, noonUtc.AddHours(-12));
    }

    public DateTimeOffset At(ServiceTime time) => Anchor.AddSeconds(time.TotalSeconds);

    public DateTimeOffset? At(ServiceTime? time, int shiftSeconds) =>
        time is { } t && t.TotalSeconds + shiftSeconds >= 0 ? At(ServiceTime.FromSeconds(t.TotalSeconds + shiftSeconds)) : null;

    public int SecondsSinceAnchor(DateTimeOffset instant)
    {
        var ticks = instant.UtcTicks - Anchor.UtcTicks;
        var seconds = ticks / TimeSpan.TicksPerSecond;
        if (ticks % TimeSpan.TicksPerSecond < 0) seconds--;
        return checked((int)seconds);
    }

    public static DateOnly LocalDate(DateTimeOffset instant, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, zone).DateTime);
    }

    public static IReadOnlyList<ServiceDay> Around(DateTimeOffset instant, TimeZoneInfo zone)
    {
        var today = LocalDate(instant, zone);
        return [For(today.AddDays(-1), zone), For(today, zone), For(today.AddDays(1), zone)];
    }

    public static IReadOnlyList<ServiceDay> InPlay(DateTimeOffset from, DateTimeOffset to, TimeZoneInfo zone, ServiceTime latestServiceTime)
    {
        ArgumentNullException.ThrowIfNull(zone);
        if (to < from) return [];

        var span = TimeSpan.FromSeconds(latestServiceTime.TotalSeconds);
        var days = new List<ServiceDay>(3);
        var last = LocalDate(to, zone);
        for (var date = LocalDate(from, zone).AddDays(-2); date <= last; date = date.AddDays(1))
        {
            var day = For(date, zone);
            if (day.Anchor <= to && day.Anchor + span > from) days.Add(day);
        }
        return days;
    }
}
