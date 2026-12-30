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
)
SELECT f.slug                                   AS Feed,
{{> Query.Fragments.StopColumns}},
       s.distance                               AS Distance
FROM origin o
CROSS JOIN transit.feeds f
JOIN transit.feed_versions fv ON fv.feed_version_id = f.active_version_id
CROSS JOIN LATERAL (
    SELECT st.*, st.location <-> o.pt AS distance
    FROM gtfs.stops st
    WHERE st.feed_version_id = f.active_version_id
      AND (st.location_type IS NULL OR st.location_type = 0)
      AND ST_DWithin(st.location, o.pt, @radius::double precision)
    ORDER BY st.location <-> o.pt
    LIMIT @limit
) s
WHERE f.enabled
ORDER BY s.distance, f.slug COLLATE "C", s.stop_id COLLATE "C"
LIMIT @limit;
