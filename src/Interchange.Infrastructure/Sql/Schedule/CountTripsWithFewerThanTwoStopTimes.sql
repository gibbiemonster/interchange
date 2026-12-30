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

SELECT count(*)
FROM gtfs.trips t
LEFT JOIN (
    SELECT st.trip_id, count(*) AS n
    FROM gtfs.stop_times st
    WHERE st.feed_version_id = @version
    GROUP BY st.trip_id
) s ON s.trip_id = t.trip_id
WHERE t.feed_version_id = @version
  AND coalesce(s.n, 0) < 2;
