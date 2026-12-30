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

using Interchange.Domain.Schedule;

namespace Interchange.Api.GraphQL;

internal sealed class LocationTypeType() : MappedEnumType<LocationType>("LocationType",
    "Get the kind of place a Stop is.",
    (LocationType.Stop, "STOP", "Use for a place where riders board or leave a vehicle, such as a stop or platform."),
    (LocationType.Station, "STATION", "Use for a building or area that groups platforms."),
    (LocationType.EntranceExit, "ENTRANCE_EXIT", "Use for where riders enter or leave a station from the street."),
    (LocationType.GenericNode, "GENERIC_NODE", "Use for a point inside a station, for wayfinding."),
    (LocationType.BoardingArea, "BOARDING_AREA", "Use for a specific spot on a platform where riders board."));
