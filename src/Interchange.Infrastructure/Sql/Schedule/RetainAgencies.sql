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

WITH deleted_agencies AS (
    DELETE FROM gtfs.agency a
    WHERE a.feed_version_id = @version
      AND NOT COALESCE(a.agency_id = ANY (@agencies::text[]), @keepUnassigned)
    RETURNING a.agency_id
),
deleted_routes AS (
    DELETE FROM gtfs.routes r
    WHERE r.feed_version_id = @version
      AND NOT COALESCE(r.agency_id = ANY (@agencies::text[]), @keepUnassigned)
    RETURNING r.route_id
),
deleted_trips AS (
    DELETE FROM gtfs.trips t
    USING deleted_routes d
    WHERE t.feed_version_id = @version
      AND t.route_id = d.route_id
    RETURNING t.trip_id
),
deleted_stop_times AS (
    DELETE FROM gtfs.stop_times st
    USING deleted_trips d
    WHERE st.feed_version_id = @version
      AND st.trip_id = d.trip_id
    RETURNING 1
),
deleted_frequencies AS (
    DELETE FROM gtfs.frequencies f
    USING deleted_trips d
    WHERE f.feed_version_id = @version
      AND f.trip_id = d.trip_id
    RETURNING 1
)
SELECT (SELECT count(*) FROM deleted_agencies)    AS Agencies,
       (SELECT count(*) FROM deleted_routes)      AS Routes,
       (SELECT count(*) FROM deleted_trips)       AS Trips,
       (SELECT count(*) FROM deleted_stop_times)  AS StopTimes,
       (SELECT count(*) FROM deleted_frequencies) AS Frequencies;
