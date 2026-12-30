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

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule.Timetable;

namespace Interchange.Api.GraphQL;

internal static class NodeIds
{
    public const string Stop = "Stop";
    public const string Route = "Route";
    public const string ScheduledTrip = "ScheduledTrip";
    public const string Trip = "Trip";
    public const string Vehicle = "Vehicle";
    public const string Alert = "Alert";
    public const string Feed = "Feed";
    public const string Org = "Org";

    public const string FormatDescription =
        "Read a globally unique, readable ID in format v1. Feed-scoped objects use `{feed}:{Type}:{local}`, e.g. `nyct:Stop:A27N`, "
        + "where {local} is the GTFS id. Trips (dated runs) use `{feed}:Trip:{yyyyMMdd}[T{HHmmss}]:{tripId}`, with the service date and, "
        + "for a frequency-based run, the start time (hours can exceed 24). Feeds and orgs use `Feed:{slug}` and `Org:{slug}`. "
        + "Treat IDs without a version prefix as v1. Expect a future format to start with `v2:`. Vehicle and Alert IDs come from realtime data and can change between polls.";

    private static readonly HashSet<string> FeedScoped = new(StringComparer.Ordinal) { Stop, Route, ScheduledTrip, Trip, Vehicle, Alert };

    private static readonly HashSet<string> Global = new(StringComparer.Ordinal) { Feed, Org };

    public static string Internal(FeedSlug feed, string local) => feed.Value + ":" + local;

    public static string Format(string typeName, string internalId)
    {
        if (Global.Contains(typeName)) return typeName + ":" + internalId;
        var colon = internalId.IndexOf(':', StringComparison.Ordinal);
        return colon <= 0
            ? throw new ArgumentException($"Provide a feed-scoped internal ID, not '{internalId}'.", nameof(internalId))
            : string.Concat(internalId.AsSpan(0, colon), ":", typeName, internalId.AsSpan(colon));
    }

    public static bool TryParse(string? id, out string typeName, out string internalId)
    {
        typeName = internalId = "";
        var first = id?.IndexOf(':', StringComparison.Ordinal) ?? -1;
        if (first <= 0) return false;
        var head = id![..first];
        var rest = id[(first + 1)..];
        if (Global.Contains(head))
        {
            if (!FeedSlug.TryCreate(rest, out _)) return false;
            (typeName, internalId) = (head, rest);
            return true;
        }

        var second = rest.IndexOf(':', StringComparison.Ordinal);
        if (!FeedSlug.TryCreate(head, out _) || second <= 0) return false;
        var type = rest[..second];
        var local = rest[(second + 1)..];
        if (!FeedScoped.Contains(type) || local.Length == 0) return false;
        if (type == Trip && !TryParseRun(local, out _)) return false;
        (typeName, internalId) = (type, head + ":" + local);
        return true;
    }

    public static bool TrySplit(object? internalId, [NotNullWhen(true)] out FeedSlug? feed, out string local)
    {
        feed = null;
        local = "";
        if (internalId is not string id) return false;
        var colon = id.IndexOf(':', StringComparison.Ordinal);
        if (colon <= 0 || colon == id.Length - 1 || !FeedSlug.TryCreate(id[..colon], out feed)) return false;
        local = id[(colon + 1)..];
        return true;
    }

    public static string FormatRun(TripInstanceKey key)
    {
        var date = key.ServiceDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        if (key.StartTime is not { } start) return date + ":" + key.TripId;
        var s = start.TotalSeconds;
        return string.Create(CultureInfo.InvariantCulture, $"{date}T{s / 3600:00}{s / 60 % 60:00}{s % 60:00}:{key.TripId}");
    }

    public static bool TryParseRun(string local, out TripInstanceKey key)
    {
        key = default;
        var colon = local.IndexOf(':', StringComparison.Ordinal);
        if (colon < 8 || colon == local.Length - 1) return false;
        var head = local.AsSpan(0, colon);
        if (!AllDigits(head[..8])
            || !DateOnly.TryParseExact(head[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return false;
        ServiceTime? start = null;
        if (head.Length > 8)
        {
            if (head[8] != 'T' || !TryParseStart(head[9..], out var parsed)) return false;
            start = parsed;
        }
        key = new TripInstanceKey(date, local[(colon + 1)..], start);
        return true;
    }

    private static bool TryParseStart(ReadOnlySpan<char> text, out ServiceTime start)
    {
        start = default;
        if (text.Length is < 6 or > 8 || !AllDigits(text) || (text.Length > 6 && text[0] == '0')) return false;
        var hours = int.Parse(text[..^4], CultureInfo.InvariantCulture);
        var minutes = int.Parse(text[^4..^2], CultureInfo.InvariantCulture);
        var seconds = int.Parse(text[^2..], CultureInfo.InvariantCulture);
        if (minutes > 59 || seconds > 59) return false;
        start = ServiceTime.FromSeconds(hours * 3600 + minutes * 60 + seconds);
        return true;
    }

    private static bool AllDigits(ReadOnlySpan<char> text)
    {
        foreach (var c in text)
            if (!char.IsAsciiDigit(c)) return false;
        return true;
    }
}
