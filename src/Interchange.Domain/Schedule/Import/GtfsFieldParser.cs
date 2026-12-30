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

using Interchange.Domain.Schedule.Routes;
using Interchange.Domain.Schedule.Timetable;
using System.Globalization;

namespace Interchange.Domain.Schedule.Import;

public static class GtfsFieldParser
{
    public static GtfsFieldResult Parse(GtfsColumnSpec column, string? raw) => Parse(column, raw.AsSpan());

    public static GtfsFieldResult Parse(GtfsColumnSpec column, ReadOnlySpan<char> raw)
    {
        var value = raw.Trim();
        if (value.IsEmpty)
            return column.IsRequired ? GtfsFieldResult.Invalid(GtfsIssueCodes.MissingRequiredValue) : GtfsFieldResult.Null;

        var result = column.Type switch
        {
            GtfsFieldType.Color => ParseColor(value),
            GtfsFieldType.Date => ParseDate(value),
            GtfsFieldType.Time => ServiceTime.TryParse(value, out var t)
                ? GtfsFieldResult.Ok(GtfsValue.FromInteger(t.TotalSeconds))
                : GtfsFieldResult.Invalid(GtfsIssueCodes.InvalidTime),
            GtfsFieldType.Enum => ParseEnum(column, value),
            GtfsFieldType.Integer or GtfsFieldType.NonNegativeInteger or GtfsFieldType.PositiveInteger or GtfsFieldType.NonZeroInteger
                => ParseInteger(column.Type, value),
            GtfsFieldType.Float or GtfsFieldType.NonNegativeFloat or GtfsFieldType.PositiveFloat
                or GtfsFieldType.Latitude or GtfsFieldType.Longitude => ParseFloat(column.Type, value),
            GtfsFieldType.CurrencyAmount => decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var d)
                ? GtfsFieldResult.Ok(GtfsValue.FromDecimal(d))
                : GtfsFieldResult.Invalid(GtfsIssueCodes.InvalidDecimal),
            _ => ParseText(column, value),
        };

        return result.Outcome == GtfsFieldOutcome.Ok && value.Length != raw.Length
            ? GtfsFieldResult.Coerced(result.Value, GtfsIssueCodes.WhitespaceTrimmed)
            : result;
    }

    private static GtfsFieldResult ParseText(GtfsColumnSpec column, ReadOnlySpan<char> value)
    {
        if (column.EnumValues is { } allowed)
        {
            foreach (var candidate in allowed)
            {
                if (value.SequenceEqual(candidate)) return GtfsFieldResult.Ok(GtfsValue.FromText(candidate));
            }
            return GtfsFieldResult.Invalid(GtfsIssueCodes.InvalidEnum);
        }
        return GtfsFieldResult.Ok(GtfsValue.FromText(new string(value)));
    }

    private static GtfsFieldResult ParseColor(ReadOnlySpan<char> value) =>
        GtfsColor.TryParse(value, out var color, out var coerced)
            ? coerced
                ? GtfsFieldResult.Coerced(GtfsValue.FromText(color.Hex), GtfsIssueCodes.ColorNormalized)
                : GtfsFieldResult.Ok(GtfsValue.FromText(color.Hex))
            : GtfsFieldResult.Invalid(GtfsIssueCodes.InvalidColor);

    private static GtfsFieldResult ParseDate(ReadOnlySpan<char> value)
    {
        if (GtfsDate.TryParse(value, out var date)) return GtfsFieldResult.Ok(GtfsValue.FromDate(date.Value));
        return DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var iso)
            ? GtfsFieldResult.Coerced(GtfsValue.FromDate(iso), GtfsIssueCodes.DateFormatCoerced)
            : GtfsFieldResult.Invalid(GtfsIssueCodes.InvalidDate);
    }

    private static GtfsFieldResult ParseEnum(GtfsColumnSpec column, ReadOnlySpan<char> value)
    {
        if (!long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n))
            return GtfsFieldResult.Invalid(GtfsIssueCodes.InvalidEnum);
        var text = n.ToString(CultureInfo.InvariantCulture);
        var known = column.EnumValues is null || column.EnumValues.Contains(text);
        return known
            ? GtfsFieldResult.Ok(GtfsValue.FromInteger(n))
            : GtfsFieldResult.Coerced(GtfsValue.FromInteger(n), GtfsIssueCodes.EnumValueOutOfSpec);
    }

    private static GtfsFieldResult ParseInteger(GtfsFieldType type, ReadOnlySpan<char> value)
    {
        string? coercion = null;
        if (!long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n))
        {
            if (!double.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var d)
                || d != Math.Truncate(d) || Math.Abs(d) > long.MaxValue)
                return GtfsFieldResult.Invalid(GtfsIssueCodes.InvalidInteger);
            n = (long)d;
            coercion = GtfsIssueCodes.IntegerFromDecimal;
        }

        var inRange = type switch
        {
            GtfsFieldType.NonNegativeInteger => n >= 0,
            GtfsFieldType.PositiveInteger => n > 0,
            GtfsFieldType.NonZeroInteger => n != 0,
            _ => true,
        };
        if (!inRange) return GtfsFieldResult.Invalid(GtfsIssueCodes.OutOfRange);

        var parsed = GtfsValue.FromInteger(n);
        return coercion is null ? GtfsFieldResult.Ok(parsed) : GtfsFieldResult.Coerced(parsed, coercion);
    }

    private static GtfsFieldResult ParseFloat(GtfsFieldType type, ReadOnlySpan<char> value)
    {
        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) || !double.IsFinite(d))
            return GtfsFieldResult.Invalid(GtfsIssueCodes.InvalidFloat);
        var inRange = type switch
        {
            GtfsFieldType.NonNegativeFloat => d >= 0,
            GtfsFieldType.PositiveFloat => d > 0,
            GtfsFieldType.Latitude => d is >= -90 and <= 90,
            GtfsFieldType.Longitude => d is >= -180 and <= 180,
            _ => true,
        };
        return inRange ? GtfsFieldResult.Ok(GtfsValue.FromFloat(d)) : GtfsFieldResult.Invalid(GtfsIssueCodes.OutOfRange);
    }
}
