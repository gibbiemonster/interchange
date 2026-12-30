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

namespace Interchange.Domain.Realtime;

internal sealed class StopPatternShape : IEquatable<StopPatternShape>
{
    private const int Untimed = int.MinValue;

    private readonly Slot[] _slots;
    private readonly int _lastOffset = Untimed;

    public StopPatternShape(IReadOnlyList<PatternStop> orderedStops, int origin)
    {
        _slots = new Slot[orderedStops.Count];
        for (var i = 0; i < _slots.Length; i++)
        {
            var stop = orderedStops[i];
            var arrival = stop.Arrival is { } a ? a.TotalSeconds - origin : Untimed;
            var departure = stop.Departure is { } d ? d.TotalSeconds - origin : Untimed;
            _slots[i] = new Slot(stop.StopId, stop.StopSequence, arrival, departure, (byte)stop.PickupType, (byte)stop.DropOffType);
            if (arrival != Untimed) _lastOffset = arrival;
            else if (departure != Untimed) _lastOffset = departure;
        }
    }

    private StopPatternShape(Slot[] slots, int lastOffset)
    {
        _slots = slots;
        _lastOffset = lastOffset;
    }

    public int Count => _slots.Length;

    public int? LastOffset => OrNull(_lastOffset);

    public ShapeStop this[int index]
    {
        get
        {
            var s = _slots[index];
            return new ShapeStop(s.StopSequence, s.StopId, OrNull(s.Arrival), OrNull(s.Departure), (BoardingRule)s.PickupType, (BoardingRule)s.DropOffType);
        }
    }

    public StopPatternShape WithStopIds(Func<string, string> canonical) =>
        new([.. _slots.Select(s => s with { StopId = canonical(s.StopId) })], _lastOffset);

    public int? IndexOfSequence(int stopSequence)
    {
        int low = 0, high = _slots.Length - 1;
        while (low <= high)
        {
            var middle = (low + high) >>> 1;
            var found = _slots[middle].StopSequence;
            if (found == stopSequence) return middle;
            if (found < stopSequence) low = middle + 1;
            else high = middle - 1;
        }
        return null;
    }

    public int? IndexOfStop(string stopId, int startIndex)
    {
        for (var i = Math.Max(0, startIndex); i < _slots.Length; i++)
            if (string.Equals(_slots[i].StopId, stopId, StringComparison.Ordinal)) return i;
        return null;
    }

    public bool Equals(StopPatternShape? other) => other is not null && _slots.AsSpan().SequenceEqual(other._slots);

    public override bool Equals(object? obj) => Equals(obj as StopPatternShape);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var slot in _slots) hash.Add(slot);
        return hash.ToHashCode();
    }

    private static int? OrNull(int offset) => offset == Untimed ? null : offset;

    private readonly record struct Slot(string StopId, int StopSequence, int Arrival, int Departure, byte PickupType, byte DropOffType);
}

internal readonly record struct ShapeStop(
    int StopSequence, string StopId, int? ArrivalOffset, int? DepartureOffset, BoardingRule PickupType, BoardingRule DropOffType);
