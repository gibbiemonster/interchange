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
{{> Query.Fragments.StopColumns}}
FROM unnest(@slugs::text[], @ids::text[]) AS r(slug, id)
JOIN transit.feeds f ON f.slug = r.slug AND f.active_version_id IS NOT NULL
JOIN transit.feed_versions fv ON fv.feed_version_id = f.active_version_id
JOIN gtfs.stops s ON s.feed_version_id = f.active_version_id AND s.parent_station = r.id
ORDER BY f.slug COLLATE "C", s.parent_station COLLATE "C", s.stop_id COLLATE "C";
