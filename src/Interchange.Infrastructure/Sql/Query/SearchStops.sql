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

WITH q AS (
    SELECT gtfs.search_text(@text) AS text
),
by_words AS (
    SELECT f.slug, m.*,
           CASE WHEN m.name_text = q.text THEN 3.0
                WHEN starts_with(m.name_text, q.text) THEN 2.0
                ELSE 1.5 END AS match
    FROM q CROSS JOIN transit.feeds f
    CROSS JOIN LATERAL (
        SELECT s.* FROM gtfs.stop_search s
        WHERE s.feed_version_id = f.active_version_id AND s.words @@ gtfs.search_query(@text)
    ) m
    WHERE f.enabled
),
-- Only for typos: when nothing has the words as typed.
by_likeness AS (
    SELECT f.slug, m.*, 2.0 * word_similarity(q.text, m.name_text) AS match
    FROM q CROSS JOIN transit.feeds f
    CROSS JOIN LATERAL gtfs.stops_named_like(f.active_version_id, q.text) m
    WHERE f.enabled AND NOT EXISTS (SELECT 1 FROM by_words)
),
found AS (
    SELECT * FROM by_words
    UNION ALL
    SELECT * FROM by_likeness
),
ranked AS (
    SELECT found.slug, found.feed_version_id, found.stop_id,
           found.match
           + CASE WHEN found.is_station THEN 0.75 ELSE 0 END
           -- How busy it is: about 0.6 for a quiet bus stop, 1.5 for a big station.
           + ln(1 + found.visits) / 8
           -- Being in the same metro area outweighs a better match elsewhere; being around the corner helps a little more.
           + CASE WHEN d.meters IS NULL THEN 0 ELSE 3 * exp(-d.meters / 30000) + exp(-d.meters / 2000) END AS score
    FROM found
    -- LIMIT keeps this a lookup per match. As a plain join, every stop of every feed is read to place a few.
    CROSS JOIN LATERAL (
        -- Beyond 1000 km it's all just far, and exp() fails on numbers too small to hold.
        SELECT least(1e6, ST_Distance(s.location, ST_SetSRID(ST_MakePoint(@lon::double precision, @lat::double precision), 4326)::geography, false)) AS meters
        FROM gtfs.stops s
        WHERE s.feed_version_id = found.feed_version_id AND s.stop_id = found.stop_id
        LIMIT 1
    ) d
)
SELECT r.slug                                   AS Feed,
{{> Query.Fragments.StopColumns}}
FROM (
    SELECT * FROM ranked
    ORDER BY score DESC, slug COLLATE "C", stop_id COLLATE "C"
    LIMIT @limit
) r
JOIN gtfs.stops s ON s.feed_version_id = r.feed_version_id AND s.stop_id = r.stop_id
JOIN transit.feed_versions fv ON fv.feed_version_id = r.feed_version_id
ORDER BY r.score DESC, r.slug COLLATE "C", s.stop_id COLLATE "C";
