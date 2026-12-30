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

namespace Interchange.Domain.Schedule.Import;

public enum GtfsValueKind
{
    Null,
    Text,
    Integer,
    Float,
    Decimal,
    Date,
}

public readonly record struct GtfsValue
{
    private GtfsValue(GtfsValueKind kind, string? text = null, long integer = 0, double @float = 0, decimal @decimal = 0, DateOnly date = default)
    {
        Kind = kind;
        Text = text;
        Integer = integer;
        Float = @float;
        Decimal = @decimal;
        Date = date;
    }

    public GtfsValueKind Kind { get; }
    public string? Text { get; }
    public long Integer { get; }
    public double Float { get; }
    public decimal Decimal { get; }
    public DateOnly Date { get; }

    public static GtfsValue Null => default;
    internal static GtfsValue FromText(string value) => new(GtfsValueKind.Text, text: value);
    internal static GtfsValue FromInteger(long value) => new(GtfsValueKind.Integer, integer: value);
    internal static GtfsValue FromFloat(double value) => new(GtfsValueKind.Float, @float: value);
    internal static GtfsValue FromDecimal(decimal value) => new(GtfsValueKind.Decimal, @decimal: value);
    internal static GtfsValue FromDate(DateOnly value) => new(GtfsValueKind.Date, date: value);
}

public enum GtfsFieldOutcome
{
    Null,

    Ok,

    Coerced,

    Invalid,
}

public readonly record struct GtfsFieldResult(GtfsFieldOutcome Outcome, GtfsValue Value, string? IssueCode)
{
    public static GtfsFieldResult Null { get; } = new(GtfsFieldOutcome.Null, GtfsValue.Null, null);
    internal static GtfsFieldResult Ok(GtfsValue value) => new(GtfsFieldOutcome.Ok, value, null);
    internal static GtfsFieldResult Coerced(GtfsValue value, string code) => new(GtfsFieldOutcome.Coerced, value, code);
    public static GtfsFieldResult Invalid(string code) => new(GtfsFieldOutcome.Invalid, GtfsValue.Null, code);

    public bool HasValue => Outcome is GtfsFieldOutcome.Ok or GtfsFieldOutcome.Coerced;
}
