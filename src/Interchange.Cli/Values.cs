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
using System.Text.RegularExpressions;
using Interchange.Domain.Registry;

namespace Interchange.Cli;

/// <summary>How values are typed. What's shown is written the same way, so it can be typed back.</summary>
internal static partial class Values
{
    private const string None = "none";
    private const string Manual = "manual";

    private static readonly (string Name, RealtimeFeedKinds Kind)[] KindNames =
        [("trips", RealtimeFeedKinds.TripUpdates), ("vehicles", RealtimeFeedKinds.VehiclePositions), ("alerts", RealtimeFeedKinds.Alerts)];

    public static T? Unless<T>(string value, Func<string, T> parse) where T : class => value == None ? null : parse(value);

    public static double? Number(string value) => value == None ? null
        : double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number
        : throw new UsageException($"Check that '{value}' is a number.");

    public static long? Count(string value) => value == None ? null : Id(value);

    public static long Id(string value) => long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id
        : throw new UsageException($"Check that '{value}' is a whole number.");

    public static bool? YesNo(string value) => value switch
    {
        None => null,
        "yes" => true,
        "no" => false,
        _ => throw new UsageException($"Check that '{value}' is yes, no or none."),
    };

    public static TimeSpan Duration(string value)
    {
        if (DurationPattern().Match(value) is not { Success: true } match || !int.TryParse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture, out var count))
            throw new UsageException($"Check that '{value}' is a duration. Write it like 90s, 5m, 6h or 1d.");
        return match.Groups[2].Value switch
        {
            "s" => TimeSpan.FromSeconds(count),
            "m" => TimeSpan.FromMinutes(count),
            "h" => TimeSpan.FromHours(count),
            _ => TimeSpan.FromDays(count),
        };
    }

    public static string Duration(TimeSpan span) => span == TimeSpan.Zero ? "0s"
        : span.Ticks % TimeSpan.TicksPerDay == 0 ? $"{span.TotalDays:0}d"
        : span.Ticks % TimeSpan.TicksPerHour == 0 ? $"{span.TotalHours:0}h"
        : span.Ticks % TimeSpan.TicksPerMinute == 0 ? $"{span.TotalMinutes:0}m"
        : $"{span.TotalSeconds:0}s";

    public static RefreshPolicy Refresh(string value) => value == Manual ? RefreshPolicy.Manual : RefreshPolicy.Every(Duration(value));

    public static string Refresh(RefreshPolicy policy) => policy.Interval is { } interval ? Duration(interval) : Manual;

    public static AgencyFilter Agencies(string value) => value == None ? AgencyFilter.None : AgencyFilter.Of(List(value));

    public static FeedAuth Auth(string value) => value.Split(':') switch
    {
        [None] => FeedAuth.None,
        ["header", var name, var secret] => FeedAuth.Header(name, secret),
        ["query", var name, var secret] => FeedAuth.QueryParameter(name, secret),
        ["hash", var name, var secret] => FeedAuth.TimestampedHash(name, secret),
        _ => throw new UsageException($"Check that '{value}' is a way to sign in. Write it like header:X-Api-Key:my-secret, query:key:my-secret, hash:key:my-secret or none."),
    };

    public static string Auth(FeedAuth auth) => auth.Kind switch
    {
        FeedAuthKind.Header => $"header:{auth.Name}:{auth.SecretName}",
        FeedAuthKind.QueryParameter => $"query:{auth.Name}:{auth.SecretName}",
        FeedAuthKind.TimestampedHash => $"hash:{auth.Name}:{auth.SecretName}",
        _ => None,
    };

    public static RealtimeFeedKinds Kinds(string value) => List(value).Aggregate(RealtimeFeedKinds.None, (all, name) =>
        all | (KindNames.FirstOrDefault(k => k.Name == name) is { Name: not null } known ? known.Kind
            : throw new UsageException($"Check that '{name}' is a kind of live data. Use one of {string.Join(", ", KindNames.Select(k => k.Name))}.")));

    public static string Kinds(RealtimeFeedKinds kinds) => string.Join(",", KindNames.Where(k => kinds.HasFlag(k.Kind)).Select(k => k.Name));

    private static string[] List(string value) => value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    [GeneratedRegex(@"^(\d+)([smhd])$")]
    private static partial Regex DurationPattern();
}
