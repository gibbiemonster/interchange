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

public static class FrequencyExpansion
{
    public static IReadOnlyList<ServiceTime> StartsBetween(IReadOnlyList<FrequencyWindow> windows, int fromSeconds, int toSeconds)
    {
        ArgumentNullException.ThrowIfNull(windows);
        if (fromSeconds > toSeconds || windows.Count == 0) return [];

        var starts = new SortedSet<int>();
        foreach (var window in windows)
        {
            long start = window.Start.TotalSeconds;
            long end = window.End.TotalSeconds;
            long headway = window.HeadwaySeconds;

            var k = fromSeconds <= start ? 0 : (fromSeconds - start + headway - 1) / headway;
            for (var t = start + k * headway; t < end && t <= toSeconds; t += headway)
            {
                starts.Add((int)t);
            }
        }

        var result = new ServiceTime[starts.Count];
        var i = 0;
        foreach (var seconds in starts) result[i++] = ServiceTime.FromSeconds(seconds);
        return result;
    }
}
