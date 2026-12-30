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

SELECT route_id  AS RouteId,
       from_stop AS FromStop,
       to_stop   AS ToStop,
       trips     AS Trips,
       -- Latitude, longitude, latitude, longitude...
       ARRAY(SELECT c.degrees
             FROM ST_DumpPoints(m.path) p, LATERAL (VALUES (1, ST_Y(p.geom)), (2, ST_X(p.geom))) c(place, degrees)
             ORDER BY p.path[1], c.place) AS Points
FROM gtfs.map_segments m
WHERE feed_version_id = @version;
