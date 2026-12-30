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

WITH visits AS NOT MATERIALIZED (
    SELECT st.trip_id, st.stop_id, st.stop_sequence, st.arrival_time, st.departure_time,
           coalesce(st.departure_time, st.arrival_time) AS visit_time,
           coalesce(st.pickup_type, 0)::int     AS pickup_type,
           coalesce(st.drop_off_type, 0)::int   AS drop_off_type,
           coalesce(st.stop_headsign, t.trip_headsign) AS headsign,
           t.route_id, t.service_id, t.direction_id
    FROM gtfs.stop_times st
    JOIN gtfs.trips t ON t.feed_version_id = st.feed_version_id AND t.trip_id = st.trip_id
    WHERE st.feed_version_id = @version
      AND st.stop_id = ANY(@stopIds)
      AND t.service_id = ANY(@serviceIds)
      AND NOT EXISTS (SELECT 1 FROM gtfs.frequencies fr WHERE fr.feed_version_id = st.feed_version_id AND fr.trip_id = st.trip_id)
),
hits AS (
    (
        SELECT v.*
        FROM visits v
        WHERE v.visit_time BETWEEN @fromSeconds AND @toSeconds
        ORDER BY v.visit_time, v.trip_id, v.stop_sequence
        LIMIT @limit
    )
    UNION ALL
    SELECT v.*
    FROM visits v
    WHERE cardinality(@lookbackTripIds::text[]) > 0
      AND v.trip_id = ANY(@lookbackTripIds::text[])
      AND v.visit_time >= @lookbackFromSeconds AND v.visit_time < @fromSeconds
)
SELECT h.trip_id                                AS TripId,
       coalesce(h.route_id, '')                 AS RouteId,
       coalesce(h.service_id, '')               AS ServiceId,
       h.direction_id::int                      AS DirectionId,
       h.headsign                               AS Headsign,
       h.stop_id                                AS StopId,
       h.stop_sequence                          AS StopSequence,
       h.arrival_time                           AS Arrival,
       h.departure_time                         AS Departure,
       h.pickup_type                            AS PickupType,
       h.drop_off_type                          AS DropOffType,
       h.stop_sequence = b.first_sequence       AS IsFirstStop,
       h.stop_sequence = b.last_sequence        AS IsLastStop,
       coalesce(b.first_time, h.visit_time)     AS FirstDeparture
FROM hits h
-- LIMIT keeps this a lookup per row. As a plain join, the planner reads every trip of the version to place a few hundred.
CROSS JOIN LATERAL (
    SELECT s.first_sequence, s.last_sequence, s.first_time
    FROM gtfs.trip_spans s
    WHERE s.feed_version_id = @version AND s.trip_id = h.trip_id
    LIMIT 1
) b
ORDER BY h.visit_time, h.trip_id, h.stop_sequence;
