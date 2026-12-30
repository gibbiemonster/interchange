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
using Interchange.Domain.Schedule;

namespace Interchange.Api.GraphQL;

internal sealed class VisitModel(StopVisit visit, TimeZoneInfo zone, StopVisitKind? board = null)
{
    public StopVisit Visit { get; } = visit;
    public TimeZoneInfo Zone { get; } = zone;
    public TripModel Trip => TripModel.From(Visit, Zone);
    public string? Headsign => Visit.Headsign;
    public int? StopSequence => Visit.StopSequence;
    public EstimateModel Arrival => new(Visit.Arrival, Visit.RealtimeAgeSeconds, Zone);
    public EstimateModel Departure => new(Visit.Departure, Visit.RealtimeAgeSeconds, Zone);
    public BoardingRule Pickup => Visit.PickupType;
    public BoardingRule DropOff => Visit.DropOffType;

    public string? Cursor => board is { } kind && BoardPosition.Of(Visit, kind) is { } position ? StopVisitCursor.Encode(position, kind) : null;
}
