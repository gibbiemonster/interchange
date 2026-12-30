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

-- "14 St" is found by "14th" too. The other way round already works, since what's typed only has to start a word.
CREATE FUNCTION gtfs.ordinal(p_number text) RETURNS text
LANGUAGE sql IMMUTABLE PARALLEL SAFE AS $$
    SELECT p_number || CASE
        WHEN p_number ~ '1[123]$' THEN 'th'
        WHEN p_number ~ '1$' THEN 'st'
        WHEN p_number ~ '2$' THEN 'nd'
        WHEN p_number ~ '3$' THEN 'rd'
        ELSE 'th'
    END;
$$;

CREATE OR REPLACE FUNCTION gtfs.search_words(p_text text) RETURNS tsvector
LANGUAGE sql STABLE PARALLEL SAFE AS $$
    WITH words AS (
        SELECT w FROM regexp_split_to_table(gtfs.search_text(p_text), ' ') AS w WHERE w <> ''
    ),
    spellings(forms) AS (VALUES
        ('{av,ave,avenue}'::text[]), ('{st,street,saint}'), ('{sq,square}'), ('{rd,road}'), ('{blvd,boulevard}'),
        ('{ctr,center,centre}'), ('{dr,drive}'), ('{pkwy,parkway}'), ('{hwy,highway}'), ('{pl,place}'),
        ('{sta,stn,station}'), ('{mt,mount}'), ('{ft,fort}'), ('{intl,international}'), ('{univ,u,university}'),
        ('{n,north}'), ('{s,south}'), ('{e,east}'), ('{w,west}')
    )
    SELECT coalesce(array_to_tsvector(array_agg(DISTINCT word)), ''::tsvector)
    FROM (
        SELECT w AS word FROM words
        UNION ALL
        SELECT unnest(s.forms) FROM words JOIN spellings s ON words.w = ANY (s.forms)
        UNION ALL
        -- Streets, not house numbers.
        SELECT gtfs.ordinal(w) FROM words WHERE w ~ '^[0-9]{1,3}$'
    ) every_form;
$$;

UPDATE gtfs.stop_search SET words = gtfs.search_words(name_text) WHERE name_text ~ '\m[0-9]{1,3}\M';
