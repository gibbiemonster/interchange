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

public sealed class ServiceCalendar
{
    private static readonly IReadOnlySet<string> NoServices = new HashSet<string>(StringComparer.Ordinal);

    private readonly CalendarRule[] _rules;
    private readonly Dictionary<DateOnly, HashSet<string>> _added = [];
    private readonly Dictionary<DateOnly, HashSet<string>> _removed = [];

    public ServiceCalendar(IEnumerable<CalendarRule> rules, IEnumerable<CalendarDateException> exceptions)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(exceptions);

        _rules = rules.ToArray();
        foreach (var exception in exceptions)
        {
            var byDate = exception.Type switch
            {
                CalendarExceptionType.Added => _added,
                CalendarExceptionType.Removed => _removed,
                _ => throw new ArgumentOutOfRangeException(
                    nameof(exceptions), exception.Type, $"Use a known calendar_dates exception type for service '{exception.ServiceId}'."),
            };
            if (!byDate.TryGetValue(exception.Date, out var ids)) byDate[exception.Date] = ids = new HashSet<string>(StringComparer.Ordinal);
            ids.Add(exception.ServiceId);
        }
    }

    public static ServiceCalendar Empty { get; } = new([], []);

    public IReadOnlySet<string> ActiveServiceIds(DateOnly date)
    {
        var removed = _removed.GetValueOrDefault(date);
        var added = _added.GetValueOrDefault(date);
        HashSet<string>? active = null;

        foreach (var rule in _rules)
        {
            if (!rule.RunsOn(date) || (removed?.Contains(rule.ServiceId) ?? false)) continue;
            (active ??= new HashSet<string>(StringComparer.Ordinal)).Add(rule.ServiceId);
        }

        if (added is not null)
        {
            active ??= new HashSet<string>(StringComparer.Ordinal);
            active.UnionWith(added);
        }

        return active ?? NoServices;
    }

    public bool IsActive(string serviceId, DateOnly date)
    {
        ArgumentNullException.ThrowIfNull(serviceId);
        if (_added.TryGetValue(date, out var added) && added.Contains(serviceId)) return true;
        if (_removed.TryGetValue(date, out var removed) && removed.Contains(serviceId)) return false;
        foreach (var rule in _rules)
        {
            if (string.Equals(rule.ServiceId, serviceId, StringComparison.Ordinal) && rule.RunsOn(date)) return true;
        }
        return false;
    }

    public bool HasServiceBetween(DateOnly first, DateOnly last)
    {
        for (var date = first; date <= last; date = date.AddDays(1))
        {
            if (ActiveServiceIds(date).Count > 0) return true;
            if (date == DateOnly.MaxValue) break;
        }
        return false;
    }
}
