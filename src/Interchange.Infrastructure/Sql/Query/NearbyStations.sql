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

WITH origin AS (
    SELECT ST_SetSRID(ST_MakePoint(@lon::double precision, @lat::double precision), 4326)::geography AS pt
),
candidates AS (
    SELECT f.slug, c.feed_version_id, c.stop_id, c.location_type, c.parent_station, c.distance
    FROM origin o
    CROSS JOIN transit.feeds f
    CROSS JOIN LATERAL (
        SELECT st.feed_version_id, st.stop_id, coalesce(st.location_type, 0) AS location_type,
               st.parent_station, st.location <-> o.pt AS distance
        FROM gtfs.stops st
        WHERE st.feed_version_id = f.active_version_id
          AND (st.location_type IS NULL OR st.location_type BETWEEN 0 AND 4)
          AND ST_DWithin(st.location, o.pt, @radius::double precision)
        ORDER BY st.location <-> o.pt
        LIMIT @candidateLimit
    ) c
    WHERE f.enabled AND f.active_version_id IS NOT NULL
),
votes AS (
    SELECT c.slug, c.feed_version_id, c.distance,
           CASE WHEN c.location_type = 1 THEN c.stop_id
                WHEN p.stop_id IS NOT NULL THEN p.stop_id
                ELSE c.stop_id END AS station_id,
           (c.location_type = 1 OR p.stop_id IS NOT NULL OR c.location_type = 0) AS counts
    FROM candidates c
    LEFT JOIN gtfs.stops p
           ON p.feed_version_id = c.feed_version_id
          AND p.stop_id = c.parent_station
          AND c.location_type <> 1
),
stations AS (
    SELECT slug, feed_version_id, station_id, min(distance) AS distance
    FROM votes
    WHERE counts
    GROUP BY slug, feed_version_id, station_id
)
SELECT st.slug                                  AS Feed,
{{> Query.Fragments.StopColumns}},
       st.distance                              AS Distance
FROM stations st
JOIN gtfs.stops s ON s.feed_version_id = st.feed_version_id AND s.stop_id = st.station_id
JOIN transit.feed_versions fv ON fv.feed_version_id = st.feed_version_id
ORDER BY st.distance, st.slug COLLATE "C", s.stop_id COLLATE "C"
LIMIT @limit;
