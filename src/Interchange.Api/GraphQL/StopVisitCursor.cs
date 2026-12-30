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

using System.Buffers.Text;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Interchange.Domain.Realtime;

namespace Interchange.Api.GraphQL;

internal static class StopVisitCursor
{
    private const int Version = 1;

    public static string Encode(BoardPosition position, StopVisitKind kind)
    {
        var payload = new JsonArray(
            Version, KindCode(kind), position.Time.UtcTicks, position.RouteId, position.Trip.ToString(), position.StopId, position.StopSequence);
        return Base64Url.EncodeToString(Encoding.UTF8.GetBytes(payload.ToJsonString()));
    }

    public static bool TryDecode(string? cursor, StopVisitKind kind, out BoardPosition position)
    {
        position = default;
        try
        {
            if (string.IsNullOrEmpty(cursor) || JsonNode.Parse(Base64Url.DecodeFromChars(cursor)) is not JsonArray { Count: 7 } fields) return false;
            if (fields[0]?.GetValue<int>() != Version || fields[1]?.GetValue<string>() != KindCode(kind)) return false;
            if (fields[4]?.GetValue<string>() is not { } trip || !TripInstanceKey.TryParse(trip, out var key)) return false;
            if (fields[5]?.GetValue<string>() is not { Length: > 0 } stopId) return false;
            var time = new DateTimeOffset(fields[2]!.GetValue<long>(), TimeSpan.Zero);
            position = new BoardPosition(time, fields[3]?.GetValue<string>(), key, stopId, fields[6]?.GetValue<int>());
            return true;
        }
        catch (Exception e) when (e is FormatException or JsonException or InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }

    private static string KindCode(StopVisitKind kind) => kind == StopVisitKind.Departures ? "D" : "A";
}
