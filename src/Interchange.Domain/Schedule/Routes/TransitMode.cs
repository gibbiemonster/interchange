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

namespace Interchange.Domain.Schedule.Routes;

public enum TransitMode
{
    Tram,
    Subway,
    Rail,
    Bus,
    Ferry,
    CableTram,
    AerialLift,
    Funicular,
    Trolleybus,
    Monorail,
    Other,
}

public static class TransitModes
{
    public static TransitMode FromRouteType(int routeType) => routeType switch
    {
        0 => TransitMode.Tram,
        1 => TransitMode.Subway,
        2 => TransitMode.Rail,
        3 => TransitMode.Bus,
        4 => TransitMode.Ferry,
        5 => TransitMode.CableTram,
        6 => TransitMode.AerialLift,
        7 => TransitMode.Funicular,
        11 => TransitMode.Trolleybus,
        12 => TransitMode.Monorail,
        >= 100 and <= 199 => TransitMode.Rail,
        >= 200 and <= 299 => TransitMode.Bus,
        >= 400 and <= 499 => routeType == 405 ? TransitMode.Monorail : TransitMode.Subway,
        >= 700 and <= 799 => TransitMode.Bus,
        800 => TransitMode.Trolleybus,
        >= 900 and <= 999 => TransitMode.Tram,
        >= 1000 and <= 1099 => TransitMode.Ferry,
        >= 1200 and <= 1299 => TransitMode.Ferry,
        >= 1300 and <= 1399 => TransitMode.AerialLift,
        >= 1400 and <= 1499 => TransitMode.Funicular,
        _ => TransitMode.Other,
    };

    internal static bool IsRail(this TransitMode mode) =>
        mode is TransitMode.Subway or TransitMode.Rail or TransitMode.Tram or TransitMode.Monorail;
}
