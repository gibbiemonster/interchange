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

SELECT f.slug                                   AS Feed,
{{> Query.Fragments.RouteColumns}}
FROM unnest(@slugs::text[], @ids::text[]) AS q(slug, id)
JOIN transit.feeds f ON f.slug = q.slug AND f.active_version_id IS NOT NULL
JOIN gtfs.routes r ON r.feed_version_id = f.active_version_id AND r.route_id = q.id
ORDER BY f.slug COLLATE "C", r.route_id COLLATE "C";
