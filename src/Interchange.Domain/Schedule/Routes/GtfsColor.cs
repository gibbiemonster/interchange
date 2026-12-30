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

namespace Interchange.Domain.Schedule.Routes;

internal readonly record struct GtfsColor
{
    private GtfsColor(string hex) => Hex = hex;

    public string Hex { get; }

    public static bool TryParse(ReadOnlySpan<char> raw, out GtfsColor color, out bool coerced)
    {
        color = default;
        var span = raw.Trim();
        coerced = span.Length != raw.Length;
        if (span.Length > 0 && span[0] == '#')
        {
            span = span[1..];
            coerced = true;
        }
        if (span.Length != 6) return false;
        Span<char> upper = stackalloc char[6];
        for (var i = 0; i < 6; i++)
        {
            if (!Uri.IsHexDigit(span[i])) return false;
            upper[i] = char.ToUpperInvariant(span[i]);
        }
        color = new GtfsColor(new string(upper));
        return true;
    }

    public static GtfsColor Parse(string raw) =>
        TryParse(raw, out var color, out _) ? color : throw new DomainException($"Use a GTFS color of six hex digits, got '{raw}'.");

    public override string ToString() => Hex;
}
