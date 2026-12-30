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


SELECT agency_timezone
FROM (SELECT agency_timezone, row_number() OVER (ORDER BY agency_id NULLS FIRST) AS position
      FROM gtfs.agency
      WHERE feed_version_id = @version) a
WHERE agency_timezone IS NOT NULL
GROUP BY agency_timezone
ORDER BY min(position);

SELECT EXISTS (SELECT 1 FROM gtfs.agency WHERE feed_version_id = @version AND agency_timezone IS NULL);

SELECT feed_start_date AS StartDate, feed_end_date AS EndDate
FROM gtfs.feed_info
WHERE feed_version_id = @version;

SELECT (SELECT min(c.start_date) FROM gtfs.calendar c WHERE c.feed_version_id = @version) AS CalendarStart,
       (SELECT max(c.end_date) FROM gtfs.calendar c WHERE c.feed_version_id = @version)   AS CalendarEnd,
       (SELECT min(cd.date) FROM gtfs.calendar_dates cd WHERE cd.feed_version_id = @version AND cd.exception_type = 1) AS AddedDatesStart,
       (SELECT max(cd.date) FROM gtfs.calendar_dates cd WHERE cd.feed_version_id = @version AND cd.exception_type = 1) AS AddedDatesEnd;
