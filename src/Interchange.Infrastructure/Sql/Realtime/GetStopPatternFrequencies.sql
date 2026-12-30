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

SELECT trip_id                         AS TripId,
       start_time                      AS StartTime,
       end_time                        AS EndTime,
       headway_secs                    AS HeadwaySeconds,
       coalesce(exact_times, 0) = 1    AS ExactTimes
FROM gtfs.frequencies
WHERE feed_version_id = @VersionId
ORDER BY trip_id COLLATE "C", start_time;
