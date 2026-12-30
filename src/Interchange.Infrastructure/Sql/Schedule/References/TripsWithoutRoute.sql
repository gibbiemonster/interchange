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

WITH orphans AS (
    DELETE FROM gtfs.trips t
    WHERE t.feed_version_id = @version
      AND NOT EXISTS (SELECT 1 FROM gtfs.routes r WHERE r.feed_version_id = @version AND r.route_id = t.route_id)
    RETURNING t.trip_id, t.route_id
),
dependent_stop_times AS (
    DELETE FROM gtfs.stop_times st
    USING orphans o
    WHERE st.feed_version_id = @version AND st.trip_id = o.trip_id
    RETURNING 1
),
dependent_frequencies AS (
    DELETE FROM gtfs.frequencies f
    USING orphans o
    WHERE f.feed_version_id = @version AND f.trip_id = o.trip_id
    RETURNING 1
)
SELECT (SELECT count(*) FROM orphans)      AS Count,
       (SELECT min(route_id) FROM orphans) AS SampleValue,
       jsonb_build_object(
           'stop_times',  (SELECT count(*) FROM dependent_stop_times),
           'frequencies', (SELECT count(*) FROM dependent_frequencies))::text AS Dependants;
