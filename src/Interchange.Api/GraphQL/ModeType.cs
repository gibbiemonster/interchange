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

using Interchange.Domain.Schedule.Routes;

namespace Interchange.Api.GraphQL;

internal sealed class ModeType() : MappedEnumType<TransitMode>("Mode",
    "Get the kind of vehicle that serves a route.",
    (TransitMode.Tram, "TRAM", "Use for trams, streetcars or light rail."),
    (TransitMode.Subway, "SUBWAY", "Use for subways or metros."),
    (TransitMode.Rail, "RAIL", "Use for intercity or commuter rail."),
    (TransitMode.Bus, "BUS", "Use for buses."),
    (TransitMode.Ferry, "FERRY", "Use for ferries or other boats."),
    (TransitMode.CableTram, "CABLE_TRAM", "Use for street-level cable cars pulled by a cable."),
    (TransitMode.AerialLift, "AERIAL_LIFT", "Use for gondolas, aerial tramways or chairlifts."),
    (TransitMode.Funicular, "FUNICULAR", "Use for cable railways on steep slopes."),
    (TransitMode.Trolleybus, "TROLLEYBUS", "Use for electric buses powered by overhead wires."),
    (TransitMode.Monorail, "MONORAIL", "Use for monorails."),
    (TransitMode.Other, "OTHER", "Use for any other mode."));
