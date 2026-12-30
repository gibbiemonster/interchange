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

namespace Interchange.Extensions.Nyct;

internal sealed class NyctQuirks : FeedQuirks
{
    public const string QuirkName = "nyct";

    public const string SignBlack = "000000";

    private static readonly HashSet<string> Shuttles = new(StringComparer.Ordinal) { "GS", "FS", "H" };

    public override string Name => QuirkName;

    public override RoutePresentation Present(RouteFacts route, RoutePresentation computed)
    {
        computed = computed with { Badge = computed.Badge with { BackgroundColor = SignBlack } };
        var id = route.RouteId;
        if (id.Length >= 2 && id[^1] == 'X')
        {
            var line = id[..^1];
            var name = $"{line} Express";
            return computed with
            {
                Name = name,
                Description = RoutePresentationPolicy.DescriptionFor(name, route.LongName?.Trim()),
                Badge = computed.Badge with { Text = line, Shape = BadgeShape.Diamond },
            };
        }
        if (Shuttles.Contains(id) && !string.IsNullOrWhiteSpace(route.LongName))
            return computed with { Name = route.LongName.Trim(), Description = null };
        return computed;
    }
}
