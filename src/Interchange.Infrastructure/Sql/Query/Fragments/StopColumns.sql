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

       s.feed_version_id                        AS VersionId,
       s.stop_id                                AS StopId,
       s.stop_code                              AS Code,
       s.stop_name                              AS Name,
       s.stop_desc                              AS Description,
       s.stop_lat                               AS Lat,
       s.stop_lon                               AS Lon,
       coalesce(s.location_type, 0)::int        AS LocationType,
       s.parent_station                         AS ParentStation,
       s.platform_code                          AS PlatformCode,
       s.wheelchair_boarding::int               AS WheelchairBoarding,
       coalesce(s.stop_timezone, fv.timezone)   AS Timezone
