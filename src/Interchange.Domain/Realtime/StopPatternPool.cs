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

public sealed class StopPatternPool
{
    private readonly Dictionary<StopPatternShape, StopPatternShape> _shapes = [];
    private readonly Dictionary<string, string> _stopIds = new(StringComparer.Ordinal);

    public int ShapeCount => _shapes.Count;

    public StopPattern Create(string tripId, IEnumerable<PatternStop> stops)
    {
        var pattern = new StopPattern(tripId, stops);
        if (!_shapes.TryGetValue(pattern.Shape, out var shared))
        {
            shared = pattern.Shape.WithStopIds(Canonical);
            _shapes.Add(shared, shared);
        }
        return pattern.WithShape(shared);
    }

    private string Canonical(string stopId)
    {
        if (_stopIds.TryGetValue(stopId, out var known)) return known;
        _stopIds.Add(stopId, stopId);
        return stopId;
    }
}
