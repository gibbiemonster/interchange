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

SELECT st.stop_sequence                         AS StopSequence,
       st.stop_id                               AS StopId,
       s.stop_name                              AS StopName,
       st.stop_headsign                         AS StopHeadsign,
       st.arrival_time                          AS Arrival,
       st.departure_time                        AS Departure,
       coalesce(st.pickup_type, 0)::int         AS PickupType,
       coalesce(st.drop_off_type, 0)::int       AS DropOffType,
       s.stop_lat                               AS Lat,
       s.stop_lon                               AS Lon
FROM gtfs.stop_times st
LEFT JOIN gtfs.stops s ON s.feed_version_id = st.feed_version_id AND s.stop_id = st.stop_id
WHERE st.feed_version_id = @version
  AND st.trip_id = @tripId
ORDER BY st.stop_sequence;
