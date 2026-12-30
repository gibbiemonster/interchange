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

INSERT INTO gtfs.locations (feed_version_id, id, stop_name, stop_desc, geom, extras)
SELECT DISTINCT ON (id)
       @version, id, stop_name, stop_desc,
       ST_SetSRID(ST_GeomFromGeoJSON(geometry), 4326)::geography,
       extras
FROM gtfs_locations_stage
ORDER BY id, source_row;
