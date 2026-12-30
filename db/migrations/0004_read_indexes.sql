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


CREATE INDEX stop_times_stop_time ON gtfs.stop_times (feed_version_id, stop_id, (coalesce(departure_time, arrival_time)));
DROP INDEX gtfs.stop_times_stop_departure;

CREATE INDEX stops_parent_station ON gtfs.stops (feed_version_id, parent_station) WHERE parent_station IS NOT NULL;
