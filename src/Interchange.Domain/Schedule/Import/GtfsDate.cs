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
using System.Globalization;

namespace Interchange.Domain.Schedule.Import;

internal readonly record struct GtfsDate(DateOnly Value) : IComparable<GtfsDate>
{
    public static bool TryParse(ReadOnlySpan<char> text, out GtfsDate date)
    {
        date = default;
        if (text.Length != 8) return false;
        foreach (var c in text) if (c is < '0' or > '9') return false;
        if (!DateOnly.TryParseExact(text, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value)) return false;
        date = new GtfsDate(value);
        return true;
    }

    public static GtfsDate Parse(string text) =>
        TryParse(text.AsSpan().Trim(), out var date) ? date : throw new DomainException($"Use a GTFS date in YYYYMMDD format, got '{text}'.");

    public int CompareTo(GtfsDate other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
}
