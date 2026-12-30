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

using System.Text.Json;
using System.Text.Json.Serialization;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;

namespace Interchange.Infrastructure.Postgres;

internal static class FeedAuthJson
{
    public static string Serialize(FeedAuth auth) => auth.Kind switch
    {
        FeedAuthKind.None => "{}",
        FeedAuthKind.Header => JsonSerializer.Serialize(new { kind = "header", name = auth.Name, secret = auth.SecretName }),
        FeedAuthKind.QueryParameter => JsonSerializer.Serialize(new { kind = "query", name = auth.Name, secret = auth.SecretName }),
        FeedAuthKind.TimestampedHash => JsonSerializer.Serialize(new { kind = "timestamped_hash", name = auth.Name, secret = auth.SecretName }),
        _ => throw new ArgumentOutOfRangeException(nameof(auth), auth.Kind, null),
    };

    public static FeedAuth Deserialize(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind == JsonValueKind.Object && !root.EnumerateObject().Any()) return FeedAuth.None;
        string Text(string key) => root.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : throw new InvalidOperationException($"Add string '{key}' to transit.feeds.auth: {json}");
        return Text("kind") switch
        {
            "header" => FeedAuth.Header(Text("name"), Text("secret")),
            "query" => FeedAuth.QueryParameter(Text("name"), Text("secret")),
            "timestamped_hash" => FeedAuth.TimestampedHash(Text("name"), Text("secret")),
            var kind => throw new InvalidOperationException($"Check the auth kind in transit.feeds.auth; '{kind}' is unknown."),
        };
    }
}

internal static class GateOverridesJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static string Serialize(ImportGateOverrides overrides) => JsonSerializer.Serialize(new Document
    {
        MaxRowCountChange = overrides.MaxRowCountChange,
        MaxSkipRatio = overrides.MaxSkipRatio,
        MaxTableLossRatio = overrides.MaxTableLossRatio,
        MaxTripsWithFewerThanTwoStopTimes = overrides.MaxTripsWithFewerThanTwoStopTimes,
        RequireServiceCalendar = overrides.RequireServiceCalendar,
    }, Options);

    public static ImportGateOverrides Deserialize(string json)
    {
        var doc = JsonSerializer.Deserialize<Document>(json, Options) ?? new Document();
        return new ImportGateOverrides
        {
            MaxRowCountChange = doc.MaxRowCountChange,
            MaxSkipRatio = doc.MaxSkipRatio,
            MaxTableLossRatio = doc.MaxTableLossRatio,
            MaxTripsWithFewerThanTwoStopTimes = doc.MaxTripsWithFewerThanTwoStopTimes,
            RequireServiceCalendar = doc.RequireServiceCalendar,
        };
    }

    private sealed class Document
    {
        public double? MaxRowCountChange { get; init; }
        public double? MaxSkipRatio { get; init; }
        public double? MaxTableLossRatio { get; init; }
        public long? MaxTripsWithFewerThanTwoStopTimes { get; init; }
        public bool? RequireServiceCalendar { get; init; }
    }
}

internal static class StatsJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string Serialize(VersionStats? stats) => stats is null
        ? "{}"
        : JsonSerializer.Serialize(new StatsDocument(
            stats.RowCounts.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToDictionary(StringComparer.Ordinal),
            stats.TripsWithFewerThanTwoStopTimes, stats.RowsLoaded, stats.RowsSkipped,
            Sorted(stats.RowsSkippedByTable), Sorted(stats.RowsRemovedByTable), Sorted(stats.RowsLoadedByTable)), Options);

    public static VersionStats? Deserialize(string json)
    {
        var doc = JsonSerializer.Deserialize<StatsDocument>(json, Options);
        return doc?.RowCounts is null
            ? null
            : new VersionStats(doc.RowCounts, doc.TripsWithFewerThanTwoStopTimes, doc.RowsLoaded, doc.RowsSkipped,
                doc.RowsSkippedByTable, doc.RowsRemovedByTable, doc.RowsLoadedByTable);
    }

    private static Dictionary<string, long> Sorted(IReadOnlyDictionary<string, long> counts) =>
        counts.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToDictionary(StringComparer.Ordinal);

    private sealed record StatsDocument(
        Dictionary<string, long>? RowCounts, long TripsWithFewerThanTwoStopTimes, long RowsLoaded, long RowsSkipped,
        Dictionary<string, long>? RowsSkippedByTable = null, Dictionary<string, long>? RowsRemovedByTable = null,
        Dictionary<string, long>? RowsLoadedByTable = null);
}
