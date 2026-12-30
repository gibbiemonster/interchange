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

       r.feed_version_id                        AS VersionId,
       r.route_id                               AS RouteId,
       r.agency_id                              AS AgencyId,
       r.route_short_name                       AS ShortName,
       r.route_long_name                        AS LongName,
       r.route_desc                             AS Description,
       coalesce(r.route_type, 3)::int           AS RouteType,
       r.route_color                            AS Color,
       r.route_text_color                       AS TextColor,
       r.route_sort_order                       AS SortOrder,
       r.route_url                              AS Url
