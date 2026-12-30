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

using Interchange.Domain.SharedKernel;

namespace Interchange.Domain.Schedule.Timetable;

[Flags]
public enum ServiceWeekdays
{
    None = 0,
    Monday = 1,
    Tuesday = 2,
    Wednesday = 4,
    Thursday = 8,
    Friday = 16,
    Saturday = 32,
    Sunday = 64,
}

public sealed record CalendarRule(string ServiceId, ServiceWeekdays Weekdays, DateOnly StartDate, DateOnly EndDate)
{
    public DateOnly StartDate { get; init; } = StartDate <= EndDate
        ? StartDate
        : throw new DomainException($"Set the end date of calendar rule '{ServiceId}' on or after {StartDate:yyyy-MM-dd}; it is {EndDate:yyyy-MM-dd}.");

    public static CalendarRule? TryCreate(string serviceId, ServiceWeekdays weekdays, DateOnly startDate, DateOnly endDate) =>
        startDate <= endDate ? new CalendarRule(serviceId, weekdays, startDate, endDate) : null;

    public bool RunsOn(DateOnly date) =>
        date >= StartDate && date <= EndDate && (Weekdays & ToWeekday(date.DayOfWeek)) != ServiceWeekdays.None;

    private static ServiceWeekdays ToWeekday(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => ServiceWeekdays.Monday,
        DayOfWeek.Tuesday => ServiceWeekdays.Tuesday,
        DayOfWeek.Wednesday => ServiceWeekdays.Wednesday,
        DayOfWeek.Thursday => ServiceWeekdays.Thursday,
        DayOfWeek.Friday => ServiceWeekdays.Friday,
        DayOfWeek.Saturday => ServiceWeekdays.Saturday,
        DayOfWeek.Sunday => ServiceWeekdays.Sunday,
        _ => throw new ArgumentOutOfRangeException(nameof(day), day, "Use a day of the week."),
    };
}

public enum CalendarExceptionType
{
    Added = 1,
    Removed = 2,
}

public sealed record CalendarDateException(string ServiceId, DateOnly Date, CalendarExceptionType Type);
