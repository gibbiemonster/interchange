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

using System.Globalization;
using Interchange.Domain.Schedule.Timetable;
using Interchange.Domain.SharedKernel;

namespace Interchange.Domain.Realtime;

public readonly record struct TripInstanceKey
{
    public TripInstanceKey(DateOnly serviceDate, string tripId, ServiceTime? startTime = null)
    {
        ServiceDate = serviceDate;
        TripId = tripId;
        StartTime = startTime;
        if (string.IsNullOrEmpty(tripId)) throw new DomainException("Provide a non-empty trip id for the trip instance key.");
    }

    public DateOnly ServiceDate { get; }
    public string TripId { get; }

    public ServiceTime? StartTime { get; }

    public override string ToString()
    {
        var date = ServiceDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        return StartTime is { } start
            ? string.Concat(date, "+", start.TotalSeconds.ToString(CultureInfo.InvariantCulture), ":", TripId)
            : string.Concat(date, ":", TripId);
    }

    public static bool TryParse(string? text, out TripInstanceKey key)
    {
        key = default;
        if (text is null || text.Length < 10) return false;

        var span = text.AsSpan();
        foreach (var c in span[..8])
            if (!char.IsAsciiDigit(c)) return false;
        if (!DateOnly.TryParseExact(span[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return false;

        var rest = span[8..];
        ServiceTime? start = null;
        if (rest[0] == '+')
        {
            var colon = rest.IndexOf(':');
            if (colon < 2) return false;
            var digits = rest[1..colon];
            if (digits.Length > 1 && digits[0] == '0') return false;
            var seconds = 0L;
            foreach (var c in digits)
            {
                if (!char.IsAsciiDigit(c)) return false;
                seconds = seconds * 10 + (c - '0');
                if (seconds > int.MaxValue) return false;
            }
            start = ServiceTime.FromSeconds((int)seconds);
            rest = rest[colon..];
        }

        if (rest.Length < 2 || rest[0] != ':') return false;
        key = new TripInstanceKey(date, rest[1..].ToString(), start);
        return true;
    }

    public static TripInstanceKey Parse(string text) =>
        TryParse(text, out var key) ? key : throw new DomainException($"Write trip instance keys as yyyyMMdd[+seconds]:tripId, got '{text}'.");
}
