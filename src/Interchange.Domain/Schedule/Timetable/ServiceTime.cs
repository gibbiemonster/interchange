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

public readonly record struct ServiceTime : IComparable<ServiceTime>
{
    private ServiceTime(int totalSeconds) => TotalSeconds = totalSeconds;

    public int TotalSeconds { get; }

    public static ServiceTime FromSeconds(int totalSeconds) =>
        totalSeconds >= 0 ? new ServiceTime(totalSeconds) : throw new DomainException($"Set service time to zero or more, got {totalSeconds}s.");

    public static bool TryParse(ReadOnlySpan<char> text, out ServiceTime time)
    {
        time = default;
        var firstColon = text.IndexOf(':');
        if (firstColon is < 1 or > 3 || text.Length != firstColon + 6 || text[firstColon + 3] != ':') return false;
        if (!TryDigits(text[..firstColon], out var h)
            || !TryDigits(text.Slice(firstColon + 1, 2), out var m)
            || !TryDigits(text.Slice(firstColon + 4, 2), out var s)
            || m > 59 || s > 59) return false;
        time = new ServiceTime(h * 3600 + m * 60 + s);
        return true;
    }

    public static ServiceTime Parse(string text) =>
        TryParse(text.AsSpan().Trim(), out var time) ? time : throw new DomainException($"Use a GTFS time in H:MM:SS format, got '{text}'.");

    public TimeSpan ToTimeSpan() => TimeSpan.FromSeconds(TotalSeconds);

    public int CompareTo(ServiceTime other) => TotalSeconds.CompareTo(other.TotalSeconds);

    public static bool operator <(ServiceTime a, ServiceTime b) => a.TotalSeconds < b.TotalSeconds;
    public static bool operator >(ServiceTime a, ServiceTime b) => a.TotalSeconds > b.TotalSeconds;
    public static bool operator <=(ServiceTime a, ServiceTime b) => a.TotalSeconds <= b.TotalSeconds;
    public static bool operator >=(ServiceTime a, ServiceTime b) => a.TotalSeconds >= b.TotalSeconds;

    public override string ToString() => $"{TotalSeconds / 3600:00}:{TotalSeconds / 60 % 60:00}:{TotalSeconds % 60:00}";

    private static bool TryDigits(ReadOnlySpan<char> digits, out int value)
    {
        value = 0;
        foreach (var c in digits)
        {
            if (c is < '0' or > '9') return false;
            value = value * 10 + (c - '0');
        }
        return true;
    }
}
