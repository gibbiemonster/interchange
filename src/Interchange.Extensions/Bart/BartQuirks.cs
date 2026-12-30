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

using Interchange.Domain.Quirks;
using Interchange.Domain.Schedule.Routes;

namespace Interchange.Extensions.Bart;

/// <summary>
/// BART publishes each line as two routes, one per direction ("Blue-N" and "Blue-S"). Riders know one Blue line.
/// Its routes come in 511's regional feed beside every other Bay Area agency's, so only IDs under BART's prefix are touched.
/// </summary>
internal sealed class BartQuirks : FeedQuirks
{
    public const string QuirkName = "bart";
    public const string AgencyPrefix = "BA:";

    private const string BusBridge = "Bridge";

    private static readonly Dictionary<string, (string Name, string Sign)> Lines = new(StringComparer.Ordinal)
    {
        ["Red"] = ("Red", "R"),
        ["Orange"] = ("Orange", "O"),
        ["Yellow"] = ("Yellow", "Y"),
        ["Green"] = ("Green", "G"),
        ["Blue"] = ("Blue", "B"),
        // The airport connector. "G" would read as Green.
        ["Grey"] = ("Oakland Airport", "OAK"),
    };

    public override string Name => QuirkName;

    public override string LineKey(RouteFacts route) => LineOf(route.RouteId) is { } line ? AgencyPrefix + line : route.RouteId;

    public override RoutePresentation Present(RouteFacts route, RoutePresentation computed)
    {
        if (LineOf(route.RouteId) is not { } line) return computed;
        if (line == BusBridge)
            return computed with { Name = "Bus Bridge", Description = null, Badge = computed.Badge with { Text = "BUS" } };

        var (name, sign) = Lines[line];
        return computed with { Name = name, Badge = computed.Badge with { Text = sign, Shape = BadgeShape.Circle } };
    }

    /// <summary>"BA:Blue-N" is Blue, and "BA:BridgeA" is a bus standing in for trains. Null for anything else.</summary>
    private static string? LineOf(string routeId)
    {
        if (!routeId.StartsWith(AgencyPrefix, StringComparison.Ordinal)) return null;
        var id = routeId[AgencyPrefix.Length..];
        if (id is BusBridge + "A" or BusBridge + "B") return BusBridge;
        return (id.EndsWith("-N", StringComparison.Ordinal) || id.EndsWith("-S", StringComparison.Ordinal)) && Lines.ContainsKey(id[..^2])
            ? id[..^2]
            : null;
    }
}
