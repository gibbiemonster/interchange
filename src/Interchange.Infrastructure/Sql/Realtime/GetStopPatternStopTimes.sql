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

SELECT trip_id                           AS TripId,
       stop_sequence                     AS StopSequence,
       stop_id                           AS StopId,
       arrival_time                      AS Arrival,
       departure_time                    AS Departure,
       coalesce(pickup_type, 0)::integer   AS PickupType,
       coalesce(drop_off_type, 0)::integer AS DropOffType
FROM gtfs.stop_times
WHERE feed_version_id = @VersionId
  AND stop_id IS NOT NULL
ORDER BY trip_id COLLATE "C", stop_sequence;
