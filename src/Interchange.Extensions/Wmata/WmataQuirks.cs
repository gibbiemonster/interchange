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
using Interchange.Domain.Realtime;
using Interchange.Domain.Schedule.Routes;

namespace Interchange.Extensions.Wmata;

internal sealed class WmataQuirks : FeedQuirks
{
    public const string QuirkName = "wmata";
    public const string NonRevenueRouteId = "NR";

    private static readonly Dictionary<string, string> LineCodes = new(StringComparer.Ordinal)
    {
        ["RED"] = "RD",
        ["ORANGE"] = "OR",
        ["BLUE"] = "BL",
        ["GREEN"] = "GR",
        ["YELLOW"] = "YL",
        ["SILVER"] = "SV",
    };

    public override string Name => QuirkName;

    public override RoutePresentation Present(RouteFacts route, RoutePresentation computed)
    {
        if (!LineCodes.TryGetValue(route.RouteId, out var code)) return computed;
        var name = string.IsNullOrWhiteSpace(route.LongName) ? computed.Name : route.LongName.Trim();
        return computed with
        {
            Name = name,
            Description = null,
            Badge = computed.Badge with { Text = code, Shape = BadgeShape.Circle },
        };
    }

    public override RtFeedSnapshot Normalize(RtFeedSnapshot snapshot)
    {
        var warnings = snapshot.Warnings.ToList();
        var vehicles = snapshot.Vehicles.Select(v => Normalize(v, warnings)).ToArray();
        return snapshot with { Vehicles = vehicles, Warnings = warnings };
    }

    private static RtVehicle Normalize(RtVehicle vehicle, List<string> warnings)
    {
        if (vehicle.Trip is { RouteId: NonRevenueRouteId }) vehicle = vehicle with { Trip = null };

        if (vehicle.Vehicle is not { } descriptor
            || !WmataLicensePlate.TryParse(descriptor.LicensePlate, out var cars, out var declared))
            return vehicle;

        if (cars.Count != declared && warnings.Count < MaxWarnings)
            warnings.Add($"wmata: check vehicle {vehicle.Key} license_plate; it declares {declared} cars but lists {cars.Count}");

        var carriages = cars.Count > 0 && vehicle.Carriages.Count == 0
            ? cars.Select((car, i) => new RtCarriage(null, car, null, null, i + 1)).ToArray()
            : vehicle.Carriages;
        return vehicle with { Vehicle = descriptor with { LicensePlate = null }, Carriages = carriages };
    }

    private const int MaxWarnings = 50;
}
