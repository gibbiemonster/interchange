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

using System.Collections;
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Timetable;
using Interchange.Domain.SharedKernel;

namespace Interchange.Domain.Realtime;

public sealed record PatternStop(int StopSequence, string StopId, ServiceTime? Arrival, ServiceTime? Departure, BoardingRule PickupType, BoardingRule DropOffType);

public sealed class StopPattern
{
    private readonly StopPatternShape _shape;
    private readonly int _origin;

    public StopPattern(string tripId, IEnumerable<PatternStop> stops)
    {
        ArgumentNullException.ThrowIfNull(stops);
        PatternStop[] ordered = [.. stops.OrderBy(s => s.StopSequence)];
        if (ordered.Length == 0) throw new DomainException($"Add at least one stop to the stop pattern of trip '{tripId}'.");
        for (var i = 1; i < ordered.Length; i++)
            if (ordered[i].StopSequence == ordered[i - 1].StopSequence)
                throw new DomainException($"Use each stop_sequence once in the stop pattern of trip '{tripId}'; {ordered[i].StopSequence} appears twice.");

        TripId = tripId;
        _origin = ordered.Select(s => s.Departure ?? s.Arrival).FirstOrDefault(t => t is not null)?.TotalSeconds ?? 0;
        _shape = new StopPatternShape(ordered, _origin);
    }

    internal StopPattern(string tripId, StopPatternShape shape, int origin)
    {
        TripId = tripId;
        _shape = shape;
        _origin = origin;
    }

    public string TripId { get; }

    public IReadOnlyList<PatternStop> Stops => new StopList(this);

    public ServiceTime? FirstTime => _shape.LastOffset is null ? null : ServiceTime.FromSeconds(_origin);

    public ServiceTime? LastTime => TimeAt(_shape.LastOffset);

    internal StopPatternShape Shape => _shape;

    public int? IndexOfSequence(int stopSequence) => _shape.IndexOfSequence(stopSequence);

    public int? IndexOfStop(string stopId, int startIndex) => _shape.IndexOfStop(stopId, startIndex);

    public StopPattern ShiftTo(ServiceTime start)
    {
        if (FirstTime is not { } first) throw new DomainException($"Set times on the stop pattern of trip '{TripId}' before shifting it.");
        return start == first ? this : new StopPattern(TripId, _shape, start.TotalSeconds);
    }

    internal StopPattern WithShape(StopPatternShape shape) => ReferenceEquals(shape, _shape) ? this : new StopPattern(TripId, shape, _origin);

    private PatternStop StopAt(int index)
    {
        var stop = _shape[index];
        return new PatternStop(stop.StopSequence, stop.StopId, TimeAt(stop.ArrivalOffset), TimeAt(stop.DepartureOffset), stop.PickupType, stop.DropOffType);
    }

    private ServiceTime? TimeAt(int? offset) => offset is { } o ? ServiceTime.FromSeconds(Math.Max(0, _origin + o)) : null;

    private sealed class StopList(StopPattern pattern) : IReadOnlyList<PatternStop>
    {
        public int Count => pattern._shape.Count;

        public PatternStop this[int index] => pattern.StopAt(index);

        public IEnumerator<PatternStop> GetEnumerator()
        {
            for (var i = 0; i < Count; i++) yield return this[i];
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
