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

internal sealed class VehicleStopStatusType() : MappedEnumType<RtVehicleStopStatus>("VehicleStopStatus",
    "Read where a vehicle is relative to its current stop.",
    (RtVehicleStopStatus.IncomingAt, "INCOMING_AT", "Use when the vehicle is about to arrive at the stop."),
    (RtVehicleStopStatus.StoppedAt, "STOPPED_AT", "Use when the vehicle is standing at the stop."),
    (RtVehicleStopStatus.InTransitTo, "IN_TRANSIT_TO", "Use when the vehicle is on the way to the stop."));
