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
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Routes;
using Interchange.Domain.Schedule.Timetable;

namespace Interchange.Application.Query;

public readonly record struct GtfsRef(FeedSlug Feed, string Id);

/// <summary>Where the rider is, so that search favors their own city.</summary>
public readonly record struct SearchOrigin(double Lat, double Lon);

public sealed record StopRow(
    FeedSlug Feed,
    FeedVersionId VersionId,
    string StopId,
    string? Code,
    string? Name,
    string? Description,
    double? Lat,
    double? Lon,
    LocationType LocationType,
    string? ParentStation,
    string? PlatformCode,
    bool? WheelchairBoarding,
    string? Timezone);

public sealed record StopDistanceRow(StopRow Stop, double DistanceMeters);

public sealed record RouteRow(
    FeedSlug Feed,
    FeedVersionId VersionId,
    string RouteId,
    string? AgencyId,
    string? ShortName,
    string? LongName,
    string? Description,
    int RouteType,
    string? Color,
    string? TextColor,
    int? SortOrder,
    string? Url)
{
    public RouteFacts Facts => new(RouteId, ShortName, LongName, Description, RouteType, Color, TextColor);
}

public sealed record StopRouteRow(string StopId, RouteRow Route);

public sealed record TripRow(
    FeedSlug Feed,
    FeedVersionId VersionId,
    string TripId,
    string RouteId,
    string ServiceId,
    string? Headsign,
    string? ShortName,
    int? DirectionId,
    string? BlockId,
    string? ShapeId,
    bool? WheelchairAccessible,
    bool? BikesAllowed,
    IReadOnlyList<FrequencyWindow> Frequencies);

public sealed record ScheduledVisitRow(
    string TripId,
    string RouteId,
    string ServiceId,
    int? DirectionId,
    string? Headsign,
    string StopId,
    int StopSequence,
    ServiceTime? Arrival,
    ServiceTime? Departure,
    BoardingRule PickupType,
    BoardingRule DropOffType,
    bool IsFirstStop,
    bool IsLastStop,
    ServiceTime FirstDeparture);

public sealed record FrequencyVisitRow(ScheduledVisitRow Template, IReadOnlyList<FrequencyWindow> Windows);

public sealed record ScheduledVisitQuery(
    FeedVersionId VersionId,
    IReadOnlyCollection<string> ServiceIds,
    IReadOnlyCollection<string> StopIds,
    int FromSeconds,
    int ToSeconds,
    int Limit,
    IReadOnlyCollection<string>? LookbackTripIds = null,
    int LookbackFromSeconds = 0);

public sealed record TripStopRow(
    int StopSequence,
    string StopId,
    string? StopName,
    string? StopHeadsign,
    ServiceTime? Arrival,
    ServiceTime? Departure,
    BoardingRule PickupType,
    BoardingRule DropOffType,
    double? Lat,
    double? Lon);
