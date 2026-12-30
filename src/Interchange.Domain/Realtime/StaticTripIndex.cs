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
using Interchange.Domain.Schedule.Timetable;
using Interchange.Domain.SharedKernel;

namespace Interchange.Domain.Realtime;

public sealed record StaticTrip(string TripId, string RouteId, int? DirectionId, string ServiceId, IReadOnlyList<FrequencyWindow> Frequencies)
{
    public bool IsFrequencyBased => Frequencies.Count > 0;
}

public sealed class StaticTripIndex
{
    private readonly Dictionary<string, StaticTrip> _trips = new(StringComparer.Ordinal);
    private readonly Dictionary<string, StopPattern> _patterns = new(StringComparer.Ordinal);
    private readonly Dictionary<string, StaticTrip[]> _tripsByRoute;

    public StaticTripIndex(FeedVersionId versionId, IEnumerable<StaticTrip> trips, IEnumerable<StopPattern> patterns)
    {
        ArgumentNullException.ThrowIfNull(trips);
        ArgumentNullException.ThrowIfNull(patterns);
        VersionId = versionId;

        foreach (var trip in trips)
            if (!_trips.TryAdd(trip.TripId, trip))
                throw new DomainException($"In version {versionId}, list trip '{trip.TripId}' once.");

        foreach (var pattern in patterns)
        {
            if (!_trips.ContainsKey(pattern.TripId)) continue;
            if (!_patterns.TryAdd(pattern.TripId, pattern))
                throw new DomainException($"In version {versionId}, give trip '{pattern.TripId}' one stop pattern.");
        }

        _tripsByRoute = _trips.Values
            .GroupBy(t => t.RouteId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.OrderBy(t => t.TripId, StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);
    }

    public FeedVersionId VersionId { get; }

    public int TripCount => _trips.Count;

    public StaticTrip? Trip(string tripId) => tripId is not null && _trips.TryGetValue(tripId, out var trip) ? trip : null;

    public StopPattern? Pattern(string tripId) => tripId is not null && _patterns.TryGetValue(tripId, out var pattern) ? pattern : null;

    public IReadOnlyList<StaticTrip> TripsOnRoute(string routeId) =>
        routeId is not null && _tripsByRoute.TryGetValue(routeId, out var trips) ? trips : [];
}
