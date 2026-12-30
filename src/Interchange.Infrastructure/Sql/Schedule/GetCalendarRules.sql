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

SELECT service_id AS ServiceId,
       coalesce(monday, 0)::int    AS Monday,
       coalesce(tuesday, 0)::int   AS Tuesday,
       coalesce(wednesday, 0)::int AS Wednesday,
       coalesce(thursday, 0)::int  AS Thursday,
       coalesce(friday, 0)::int    AS Friday,
       coalesce(saturday, 0)::int  AS Saturday,
       coalesce(sunday, 0)::int    AS Sunday,
       start_date AS StartDate,
       end_date   AS EndDate
FROM gtfs.calendar
WHERE feed_version_id = @version
  AND start_date IS NOT NULL
  AND end_date IS NOT NULL
ORDER BY service_id COLLATE "C";
