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

namespace Interchange.Domain.Schedule.Routes;

public sealed record RouteFacts(
    string RouteId,
    string? ShortName,
    string? LongName,
    string? Description,
    int RouteType,
    string? Color,
    string? TextColor);

public enum BadgeShape
{
    Circle,
    RoundedRect,
    Diamond,
    Rect,
    None,
}

public sealed record Badge(string Text, BadgeShape Shape, string Color, string TextColor, string BackgroundColor);

public sealed record RoutePresentation(string Name, string? Description, TransitMode Mode, Badge Badge);

public static class RoutePresentationPolicy
{
    public const string DefaultColor = "FFFFFF";

    public static RoutePresentation Compute(RouteFacts route)
    {
        var shortName = Blank(route.ShortName);
        var longName = Blank(route.LongName);
        var mode = TransitModes.FromRouteType(route.RouteType);

        var name = shortName ?? longName ?? route.RouteId;
        var text = shortName ?? route.RouteId;
        var shape = mode.IsRail() && text.Length <= 2 ? BadgeShape.Circle : BadgeShape.RoundedRect;
        var color = Hex(route.Color) ?? DefaultColor;
        var textColor = Hex(route.TextColor) ?? ContrastColor.For(color);

        return new RoutePresentation(name, DescriptionFor(name, longName ?? Blank(route.Description)), mode,
            new Badge(text, shape, color, textColor, MutedColor.For(color)));
    }

    public static string? DescriptionFor(string name, string? candidate) =>
        candidate is null || string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase) ? null : candidate;

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? Hex(string? value) =>
        value is not null && GtfsColor.TryParse(value, out var color, out _) ? color.Hex : null;
}

internal static class MutedColor
{
    public const double Strength = 0.30;

    public const int Base = 0x18;

    public static string For(string color)
    {
        var hex = GtfsColor.Parse(color).Hex;
        Span<char> result = stackalloc char[6];
        for (var i = 0; i < 6; i += 2)
        {
            var c = int.Parse(hex.AsSpan(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var muted = (int)Math.Round(Base + (c - Base) * Strength, MidpointRounding.AwayFromZero);
            muted.TryFormat(result[i..], out _, "X2", CultureInfo.InvariantCulture);
        }
        return new string(result);
    }
}

internal static class ContrastColor
{
    public const string Black = "000000";
    public const string White = "FFFFFF";

    public static string For(string background)
    {
        var l = RelativeLuminance(GtfsColor.Parse(background).Hex);
        return (l + 0.05) / 0.05 >= 1.05 / (l + 0.05) ? Black : White;
    }

    private static double RelativeLuminance(string hex)
    {
        double Channel(int offset)
        {
            var c = int.Parse(hex.AsSpan(offset, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(0) + 0.7152 * Channel(2) + 0.0722 * Channel(4);
    }
}
