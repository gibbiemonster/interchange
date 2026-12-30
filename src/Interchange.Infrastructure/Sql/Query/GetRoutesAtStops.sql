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

SELECT sv.stop_id                               AS StopId,
       f.slug                                   AS Feed,
{{> Query.Fragments.RouteColumns}}
FROM transit.feeds f
JOIN gtfs.stop_routes sv ON sv.feed_version_id = f.active_version_id AND sv.stop_id = ANY(@stopIds)
JOIN gtfs.routes r ON r.feed_version_id = f.active_version_id AND r.route_id = sv.route_id
WHERE f.slug = @feed
ORDER BY r.route_sort_order NULLS LAST, r.route_short_name COLLATE "C" NULLS LAST, r.route_id COLLATE "C", sv.stop_id COLLATE "C";
