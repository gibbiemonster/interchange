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

using Interchange.Domain.Registry;
using Interchange.Domain.Schedule.Maps;
using Interchange.Domain.Schedule.Timetable;

namespace Interchange.Application.Query;

/// <summary>Either end of a trip: a stop, or a point to walk from or to.</summary>
public sealed record TripEnd(FeedSlug? Feed, string? StopId, MapPoint? Point)
{
    public static TripEnd AtStop(FeedSlug feed, string stopId) => new(feed, stopId, null);
    public static TripEnd AtPoint(double lat, double lon) => new(null, null, new MapPoint(lat, lon));
}

public sealed record RouteSearch(TripEnd From, TripEnd To, DateTimeOffset Time, bool ArriveBy, int Limit, int ChangeMinutes);

public sealed record RoutedOption(IReadOnlyList<RoutedLeg> Legs);

/// <summary>A ride, or a walk when there's no trip. Times are the timetable's.</summary>
public sealed record RoutedLeg(RoutedStop From, RoutedStop To, DateTimeOffset Departs, DateTimeOffset Arrives, RoutedTrip? Trip, bool StaysSeated);

public sealed record RoutedStop(FeedSlug? Feed, string? StopId, string? Name, MapPoint At);

/// <summary>A run of a trip. The start time matters only to trips published as a frequency.</summary>
public sealed record RoutedTrip(FeedSlug Feed, string TripId, DateOnly ServiceDate, ServiceTime? StartTime);

/// <summary>Finds ways between two places by timetable. Knows nothing of delays, which are Interchange's to add.</summary>
public interface ITripRouter
{
    /// <summary>Whether its walks follow streets. If not, they're straight lines at a brisk pace, and need allowing for.</summary>
    bool WalksFollowStreets { get; }

    Task<IReadOnlyList<RoutedOption>> FindAsync(RouteSearch search, CancellationToken ct);
}

public sealed class TripRouterUnavailableException(string message) : Exception(message);
