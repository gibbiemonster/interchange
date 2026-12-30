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

namespace Interchange.Domain.Realtime;

public readonly record struct BoardPosition(DateTimeOffset Time, string? RouteId, TripInstanceKey Trip, string StopId, int? StopSequence)
    : IComparable<BoardPosition>
{
    public static BoardPosition? Of(StopVisit visit, StopVisitKind kind)
    {
        ArgumentNullException.ThrowIfNull(visit);
        return visit.Primary(kind).Effective is { } time
            ? new BoardPosition(time, visit.RouteId, visit.Trip, visit.StopId, visit.StopSequence)
            : null;
    }

    public int CompareTo(BoardPosition other)
    {
        var order = Time.CompareTo(other.Time);
        if (order == 0) order = string.CompareOrdinal(RouteId, other.RouteId);
        if (order == 0) order = string.CompareOrdinal(Trip.ToString(), other.Trip.ToString());
        if (order == 0) order = string.CompareOrdinal(StopId, other.StopId);
        if (order == 0) order = Nullable.Compare(StopSequence, other.StopSequence);
        return order;
    }

    public static bool operator <(BoardPosition left, BoardPosition right) => left.CompareTo(right) < 0;
    public static bool operator >(BoardPosition left, BoardPosition right) => left.CompareTo(right) > 0;
    public static bool operator <=(BoardPosition left, BoardPosition right) => left.CompareTo(right) <= 0;
    public static bool operator >=(BoardPosition left, BoardPosition right) => left.CompareTo(right) >= 0;
}
