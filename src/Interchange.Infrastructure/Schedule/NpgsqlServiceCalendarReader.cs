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

using Dapper;
using Npgsql;
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Timetable;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Schedule;

internal sealed class NpgsqlServiceCalendarReader(NpgsqlDataSource dataSource)
{
    private const int CommandTimeoutSeconds = 10;

    public async Task<ServiceCalendar> GetServiceCalendarAsync(FeedVersionId versionId, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var args = new { version = versionId.Value };
        var ruleRows = await connection.QueryAsync<CalendarRuleRecord>(Command("Schedule.GetCalendarRules", args, ct));
        var dateRows = await connection.QueryAsync<CalendarDateRecord>(Command("Schedule.GetCalendarDates", args, ct));

        var rules = new List<CalendarRule>();
        foreach (var r in ruleRows)
        {
            var weekdays = Flag(r.Monday, ServiceWeekdays.Monday) | Flag(r.Tuesday, ServiceWeekdays.Tuesday)
                | Flag(r.Wednesday, ServiceWeekdays.Wednesday) | Flag(r.Thursday, ServiceWeekdays.Thursday)
                | Flag(r.Friday, ServiceWeekdays.Friday) | Flag(r.Saturday, ServiceWeekdays.Saturday)
                | Flag(r.Sunday, ServiceWeekdays.Sunday);
            if (CalendarRule.TryCreate(r.ServiceId, weekdays, DateOnly.FromDateTime(r.StartDate), DateOnly.FromDateTime(r.EndDate)) is { } rule)
                rules.Add(rule);
        }

        var exceptions = dateRows
            .Select(d => new CalendarDateException(
                d.ServiceId, DateOnly.FromDateTime(d.Date), GtfsCodes.CalendarException(d.ExceptionType)))
            .ToList();
        return new ServiceCalendar(rules, exceptions);
    }

    private static CommandDefinition Command(string sqlName, object? args, CancellationToken ct) =>
        new(Sql.Get(sqlName), args, commandTimeout: CommandTimeoutSeconds, cancellationToken: ct);

    private static ServiceWeekdays Flag(int value, ServiceWeekdays day) => value == 1 ? day : ServiceWeekdays.None;

    private sealed class CalendarRuleRecord
    {
        public string ServiceId { get; init; } = "";
        public int Monday { get; init; }
        public int Tuesday { get; init; }
        public int Wednesday { get; init; }
        public int Thursday { get; init; }
        public int Friday { get; init; }
        public int Saturday { get; init; }
        public int Sunday { get; init; }
        public DateTime StartDate { get; init; }
        public DateTime EndDate { get; init; }
    }

    private sealed class CalendarDateRecord
    {
        public string ServiceId { get; init; } = "";
        public DateTime Date { get; init; }
        public int ExceptionType { get; init; }
    }
}
