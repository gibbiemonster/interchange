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

using System.Buffers;
using System.Text;
using System.Text.Json;
using Interchange.Domain.Schedule.Import;

namespace Interchange.Infrastructure.Schedule;

internal sealed record GeoJsonLocation(long FeatureNumber, string Id, string? StopName, string? StopDesc, string GeometryJson, string? ExtrasJson);

internal static class GeoJsonLocationsReader
{
    public static async Task<IReadOnlyList<GeoJsonLocation>> ReadAsync(Stream stream, string file, ImportIssueLog issues, CancellationToken ct)
    {
        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        }
        catch (JsonException ex)
        {
            issues.Record(IssueSeverity.Error, GtfsIssueCodes.MalformedRow, $"Fix the invalid JSON so the file can be loaded: {ex.Message}", file);
            return [];
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("features", out var features)
                || features.ValueKind != JsonValueKind.Array)
            {
                issues.Record(IssueSeverity.Error, GtfsIssueCodes.MalformedRow, "Use a GeoJSON FeatureCollection; the file was not loaded.", file);
                return [];
            }

            var result = new List<GeoJsonLocation>();
            long number = 0;
            foreach (var feature in features.EnumerateArray())
            {
                number++;
                if (TryRead(feature, number, file, issues) is { } location) result.Add(location);
            }
            return result;
        }
    }

    private static GeoJsonLocation? TryRead(JsonElement feature, long number, string file, ImportIssueLog issues)
    {
        if (feature.ValueKind != JsonValueKind.Object)
        {
            issues.RecordSkippedRow(file, number, GtfsIssueCodes.MalformedRow, "Skip the feature; it is not a JSON object.");
            return null;
        }

        var id = feature.TryGetProperty("id", out var idElement) ? idElement.ValueKind switch
        {
            JsonValueKind.String => idElement.GetString(),
            JsonValueKind.Number => idElement.GetRawText(),
            _ => null,
        } : null;
        if (string.IsNullOrWhiteSpace(id))
        {
            issues.RecordSkippedRow(file, number, GtfsIssueCodes.MissingRequiredValue, "Skip the feature; it has no id.", "id");
            return null;
        }
        id = id.Trim();

        if (!feature.TryGetProperty("geometry", out var geometry)
            || geometry.ValueKind != JsonValueKind.Object
            || !geometry.TryGetProperty("type", out var type)
            || type.GetString() is not ("Polygon" or "MultiPolygon")
            || !geometry.TryGetProperty("coordinates", out var coordinates)
            || coordinates.ValueKind != JsonValueKind.Array)
        {
            issues.RecordSkippedRow(file, number, GtfsIssueCodes.MalformedRow,
                "Skip the feature; use a Polygon or MultiPolygon geometry with coordinates.", "geometry", id);
            return null;
        }

        string? stopName = null, stopDesc = null, extras = null;
        if (feature.TryGetProperty("properties", out var properties) && properties.ValueKind == JsonValueKind.Object)
        {
            stopName = TextProperty(properties, "stop_name");
            stopDesc = TextProperty(properties, "stop_desc");
            extras = Extras(properties);
        }
        return new GeoJsonLocation(number, id, stopName, stopDesc, geometry.GetRawText(), extras);
    }

    private static string? TextProperty(JsonElement properties, string name) =>
        properties.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!.Trim()
            : null;

    private static string? Extras(JsonElement properties)
    {
        var buffer = new ArrayBufferWriter<byte>();
        var any = false;
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            foreach (var property in properties.EnumerateObject())
            {
                if (property.NameEquals("stop_name") || property.NameEquals("stop_desc")) continue;
                property.WriteTo(writer);
                any = true;
            }
            writer.WriteEndObject();
        }
        return any ? Encoding.UTF8.GetString(buffer.WrittenSpan) : null;
    }
}
