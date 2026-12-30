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
using Interchange.Domain.Schedule.Maps;

namespace Interchange.Application.Query;

public interface IScheduleReadModel
{
    Task<IReadOnlyList<StopDistanceRow>> NearbyStopsAsync(double lat, double lon, double radiusMeters, int limit, CancellationToken ct);

    Task<IReadOnlyList<StopDistanceRow>> NearbyStationsAsync(double lat, double lon, double radiusMeters, int limit, CancellationToken ct);

    Task<IReadOnlyList<StopRow>> SearchStopsAsync(string text, int limit, SearchOrigin? near, CancellationToken ct);

    Task<IReadOnlyList<StopRow>> GetStopsAsync(IReadOnlyCollection<GtfsRef> stops, CancellationToken ct);

    Task<IReadOnlyList<StopRow>> GetStopsByVersionAsync(FeedVersionId versionId, IReadOnlyCollection<string> stopIds, CancellationToken ct);

    Task<IReadOnlyList<StopRow>> GetChildStopsAsync(IReadOnlyCollection<GtfsRef> parentStations, CancellationToken ct);


    Task<IReadOnlyList<RouteRow>> GetRoutesAsync(IReadOnlyCollection<GtfsRef> routes, CancellationToken ct);

    Task<IReadOnlyList<RouteRow>> GetRoutesByVersionAsync(FeedVersionId versionId, IReadOnlyCollection<string> routeIds, CancellationToken ct);

    Task<IReadOnlyList<StopRouteRow>> GetRoutesAtStopsAsync(FeedSlug feed, IReadOnlyCollection<string> stopIds, CancellationToken ct);

    /// <summary>The feeds whose lines come into the area.</summary>
    Task<IReadOnlyList<FeedSlug>> GetMappedFeedsAsync(MapArea area, CancellationToken ct);

    Task<IReadOnlyList<MapSegment>> GetMapSegmentsAsync(FeedVersionId versionId, CancellationToken ct);

    Task<IReadOnlyList<TripRow>> GetTripsAsync(FeedVersionId versionId, IReadOnlyCollection<string> tripIds, CancellationToken ct);

    Task<IReadOnlyList<TripStopRow>> GetTripStopsAsync(FeedVersionId versionId, string tripId, CancellationToken ct);


    Task<IReadOnlyList<ScheduledVisitRow>> GetScheduledVisitsAsync(ScheduledVisitQuery query, CancellationToken ct);

    Task<IReadOnlyList<FrequencyVisitRow>> GetFrequencyVisitsAsync(
        FeedVersionId versionId, IReadOnlyCollection<string> serviceIds, IReadOnlyCollection<string> stopIds, CancellationToken ct);
}
