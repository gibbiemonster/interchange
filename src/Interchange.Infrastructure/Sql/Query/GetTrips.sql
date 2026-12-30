-- Copyright 2026 gibbiemonster
--
-- Licensed under the Apache License, Version 2.0 (the "License");
-- you may not use this file except in compliance with the License.
-- You may obtain a copy of the License at
--
--     http://www.apache.org/licenses/LICENSE-2.0
--
-- Unless required by applicable law or agreed to in writing, software
-- distributed under the License is distributed on an "AS IS" BASIS,
-- WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
-- See the License for the specific language governing permissions and
-- limitations under the License.

SELECT f.slug                                   AS Feed,
       t.feed_version_id                        AS VersionId,
       t.trip_id                                AS TripId,
       coalesce(t.route_id, '')                 AS RouteId,
       coalesce(t.service_id, '')               AS ServiceId,
       t.trip_headsign                          AS Headsign,
       t.trip_short_name                        AS ShortName,
       t.direction_id::int                      AS DirectionId,
       t.block_id                               AS BlockId,
       t.shape_id                               AS ShapeId,
       t.wheelchair_accessible::int             AS WheelchairAccessible,
       t.bikes_allowed::int                     AS BikesAllowed
FROM gtfs.trips t
JOIN transit.feed_versions fv ON fv.feed_version_id = t.feed_version_id
JOIN transit.feeds f ON f.feed_id = fv.feed_id
WHERE t.feed_version_id = @version
  AND t.trip_id = ANY(@tripIds)
ORDER BY t.trip_id COLLATE "C";
