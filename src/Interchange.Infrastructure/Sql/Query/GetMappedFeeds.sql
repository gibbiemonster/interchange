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

-- The feeds with a line somewhere in the area.
SELECT f.slug AS Feed
FROM transit.feeds f
WHERE f.enabled AND f.active_version_id IS NOT NULL
  AND EXISTS (
      SELECT FROM gtfs.map_segments m
      WHERE m.feed_version_id = f.active_version_id
        AND m.path && ST_MakeEnvelope(@west, @south, @east, @north, 4326))
ORDER BY f.slug;
