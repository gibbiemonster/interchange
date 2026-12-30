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

INSERT INTO gtfs.shape_lines (feed_version_id, shape_id, geom)
SELECT @version,
       s.shape_id,
       ST_MakeLine(ST_SetSRID(ST_MakePoint(s.shape_pt_lon, s.shape_pt_lat), 4326) ORDER BY s.shape_pt_sequence)::geography
FROM gtfs.shapes s
WHERE s.feed_version_id = @version
GROUP BY s.shape_id
HAVING count(*) >= 2;
