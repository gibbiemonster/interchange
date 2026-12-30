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

using Interchange.Application.Query;
using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;

namespace Interchange.Api.GraphQL;

internal sealed class TripModel(
    FeedSlug feed,
    TripInstanceKey key,
    FeedVersionId? versionId,
    string? routeId,
    RtTripScheduleRelationship? relationship,
    string? vehicleKey,
    TimeZoneInfo zone,
    TripInstanceView? view = null)
{
    public FeedSlug Feed { get; } = feed;
    public TripInstanceKey Key { get; } = key;
    public FeedVersionId? VersionId { get; } = versionId;
    public string? RouteId { get; } = routeId;
    public string? VehicleKey { get; } = vehicleKey;
    public TimeZoneInfo Zone { get; } = zone;

    public TripInstanceView? View { get; } = view;

    public string InternalId => NodeIds.Internal(Feed, NodeIds.FormatRun(Key));
    public string GtfsId => Key.TripId;
    public string TripId => Key.TripId;
    public DateOnly ServiceDate => Key.ServiceDate;
    public string? StartTime => Key.StartTime?.ToString();
    public RtTripScheduleRelationship ScheduleRelationship => relationship ?? RtTripScheduleRelationship.Scheduled;

    public static TripModel From(StopVisit visit, TimeZoneInfo zone) =>
        new(visit.Feed, visit.Trip, visit.VersionId, visit.RouteId, visit.Relationship, visit.VehicleKey, zone);

    public static TripModel From(FeedSlug feed, ResolvedTrip trip, TimeZoneInfo zone) =>
        new(feed, trip.Key, trip.VersionId, trip.RouteId, trip.Relationship, trip.VehicleKey, zone);

    public static TripModel From(TripInstanceView view, TimeZoneInfo zone) =>
        new(view.Feed, view.Key, view.VersionId, view.Trip?.RouteId ?? view.Realtime?.RouteId, view.Realtime?.Relationship,
            view.Realtime?.VehicleKey, zone, view);
}
