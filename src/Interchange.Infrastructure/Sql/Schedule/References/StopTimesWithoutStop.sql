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
    DELETE FROM gtfs.stop_times st
    WHERE st.feed_version_id = @version
      AND st.stop_id IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM gtfs.stops s WHERE s.feed_version_id = @version AND s.stop_id = st.stop_id)
    RETURNING st.stop_id
)
SELECT count(*) AS Count, min(stop_id) AS SampleValue FROM orphans;
