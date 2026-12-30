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

using Interchange.Domain.Realtime;

namespace Interchange.Api.GraphQL;

internal sealed class OccupancyStatusType() : MappedEnumType<RtOccupancyStatus>("OccupancyStatus",
    "Read how full a vehicle or carriage is, per GTFS Realtime.",
    (RtOccupancyStatus.Empty, "EMPTY", "Use when the vehicle is empty or nearly empty."),
    (RtOccupancyStatus.ManySeatsAvailable, "MANY_SEATS_AVAILABLE", "Use when many seats are free."),
    (RtOccupancyStatus.FewSeatsAvailable, "FEW_SEATS_AVAILABLE", "Use when a few seats are free."),
    (RtOccupancyStatus.StandingRoomOnly, "STANDING_ROOM_ONLY", "Use when no seats are free and only standing room remains."),
    (RtOccupancyStatus.CrushedStandingRoomOnly, "CRUSHED_STANDING_ROOM_ONLY", "Use when the vehicle is very crowded, with little standing room."),
    (RtOccupancyStatus.Full, "FULL", "Use when the vehicle is full."),
    (RtOccupancyStatus.NotAcceptingPassengers, "NOT_ACCEPTING_PASSENGERS", "Use when the vehicle is not taking riders."),
    (RtOccupancyStatus.NoDataAvailable, "NO_DATA_AVAILABLE", "Use when occupancy is not known."),
    (RtOccupancyStatus.NotBoardable, "NOT_BOARDABLE", "Use when riders cannot board, such as on a locomotive or a closed carriage."));
