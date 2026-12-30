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

SELECT st.trip_id                               AS TripId,
       coalesce(t.route_id, '')                 AS RouteId,
       coalesce(t.service_id, '')               AS ServiceId,
       t.direction_id::int                      AS DirectionId,
       coalesce(st.stop_headsign, t.trip_headsign) AS Headsign,
       st.stop_id                               AS StopId,
       st.stop_sequence                         AS StopSequence,
       st.arrival_time                          AS Arrival,
       st.departure_time                        AS Departure,
       coalesce(st.pickup_type, 0)::int         AS PickupType,
       coalesce(st.drop_off_type, 0)::int       AS DropOffType,
       st.stop_sequence = b.first_sequence      AS IsFirstStop,
       st.stop_sequence = b.last_sequence       AS IsLastStop,
       coalesce(b.first_time, coalesce(st.departure_time, st.arrival_time)) AS FirstDeparture
FROM gtfs.stop_times st
JOIN gtfs.trips t ON t.feed_version_id = st.feed_version_id AND t.trip_id = st.trip_id
-- LIMIT keeps this a lookup per row. As a plain join, the planner reads every trip of the version to place a few hundred.
CROSS JOIN LATERAL (
    SELECT s.first_sequence, s.last_sequence, s.first_time
    FROM gtfs.trip_spans s
    WHERE s.feed_version_id = @version AND s.trip_id = st.trip_id
    LIMIT 1
) b
WHERE st.feed_version_id = @version
  AND st.stop_id = ANY(@stopIds)
  AND t.service_id = ANY(@serviceIds)
  AND EXISTS (SELECT 1 FROM gtfs.frequencies fr WHERE fr.feed_version_id = st.feed_version_id AND fr.trip_id = st.trip_id)
ORDER BY st.trip_id COLLATE "C", st.stop_sequence;
