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

-- Facts about each stop that never change within a feed version, worked out once per import instead of per request.

CREATE EXTENSION IF NOT EXISTS unaccent;

-- The routes that call at each stop. A station has those of all its platforms.
CREATE TABLE gtfs.stop_routes (
    feed_version_id bigint  NOT NULL,
    stop_id         text    NOT NULL,
    route_id        text    NOT NULL,
    visits          integer NOT NULL,
    PRIMARY KEY (feed_version_id, stop_id, route_id)
) PARTITION BY LIST (feed_version_id);

-- What riders search: stations, and stops that aren't part of one.
CREATE TABLE gtfs.stop_search (
    feed_version_id bigint   NOT NULL,
    stop_id         text     NOT NULL,
    name_text       text     NOT NULL,
    words           tsvector NOT NULL,
    is_station      boolean  NOT NULL,
    visits          integer  NOT NULL,
    PRIMARY KEY (feed_version_id, stop_id)
) PARTITION BY LIST (feed_version_id);
-- Written once per import, so new entries go straight in; left pending, they'd slow every search until a vacuum.
CREATE INDEX stop_search_words ON gtfs.stop_search USING gin (words) WITH (fastupdate = off);
CREATE INDEX stop_search_name_trgm ON gtfs.stop_search USING gin (name_text gin_trgm_ops) WITH (fastupdate = off);

-- Lower case, no accents or apostrophes, and single spaces between words: "L'Enfant Plaza" -> "lenfant plaza".
-- Immutable so that a search is worked out before planning, and the planner knows how much it will find.
CREATE FUNCTION gtfs.search_text(p_text text) RETURNS text
LANGUAGE sql IMMUTABLE PARALLEL SAFE AS $$
    SELECT btrim(regexp_replace(
        regexp_replace(lower(unaccent(coalesce(p_text, ''))), '[''’‘`´]', '', 'g'),
        '[^[:alnum:]]+', ' ', 'g'));
$$;

-- Every word typed has to start some word of the name. Null when there are no words.
CREATE FUNCTION gtfs.search_query(p_text text) RETURNS tsquery
LANGUAGE sql IMMUTABLE PARALLEL SAFE AS $$
    SELECT string_agg(quote_literal(w) || ':*', ' & ')::tsquery
    FROM regexp_split_to_table(gtfs.search_text(p_text), ' ') AS w
    WHERE w <> '';
$$;

-- Every word of a name, plus the other ways each is written, so "Rhode Island Av" is found by "ave" and "avenue".
CREATE FUNCTION gtfs.search_words(p_text text) RETURNS tsvector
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
    ) every_form;
$$;

-- For typos. "rosyln" is only 0.43 like "rosslyn"; the default of 0.6 would miss it.
CREATE FUNCTION gtfs.stops_named_like(p_version bigint, p_text text) RETURNS SETOF gtfs.stop_search
LANGUAGE sql STABLE SET pg_trgm.word_similarity_threshold = 0.4 AS $$
    SELECT * FROM gtfs.stop_search s WHERE s.feed_version_id = p_version AND p_text <% s.name_text;
$$;

CREATE FUNCTION gtfs.build_stop_routes(p_version bigint) RETURNS void
LANGUAGE sql AS $$
    WITH served AS (
        SELECT st.stop_id, t.route_id, count(*) AS visits
        FROM gtfs.stop_times st
        JOIN gtfs.trips t ON t.feed_version_id = p_version AND t.trip_id = st.trip_id
        WHERE st.feed_version_id = p_version AND st.stop_id IS NOT NULL AND t.route_id IS NOT NULL
        GROUP BY st.stop_id, t.route_id
    ),
    with_stations AS (
        SELECT stop_id, route_id, visits FROM served
        UNION ALL
        SELECT station.stop_id, served.route_id, served.visits
        FROM served
        JOIN gtfs.stops s ON s.feed_version_id = p_version AND s.stop_id = served.stop_id
        JOIN gtfs.stops station ON station.feed_version_id = p_version AND station.stop_id = s.parent_station
    )
    INSERT INTO gtfs.stop_routes (feed_version_id, stop_id, route_id, visits)
    SELECT p_version, stop_id, route_id, least(sum(visits), 2147483647)::integer
    FROM with_stations
    GROUP BY stop_id, route_id;
$$;

-- Needs stop_routes.
CREATE FUNCTION gtfs.build_stop_search(p_version bigint) RETURNS void
LANGUAGE sql AS $$
    INSERT INTO gtfs.stop_search (feed_version_id, stop_id, name_text, words, is_station, visits)
    SELECT p_version, s.stop_id, gtfs.search_text(s.stop_name), gtfs.search_words(s.stop_name),
           coalesce(s.location_type, 0) = 1, coalesce(v.visits, 0)
    FROM gtfs.stops s
    LEFT JOIN gtfs.stops station
           ON station.feed_version_id = p_version AND station.stop_id = s.parent_station AND coalesce(s.location_type, 0) <> 1
    LEFT JOIN (
        SELECT stop_id, least(sum(visits), 2147483647)::integer AS visits
        FROM gtfs.stop_routes
        WHERE feed_version_id = p_version
        GROUP BY stop_id
    ) v ON v.stop_id = s.stop_id
    WHERE s.feed_version_id = p_version
      AND coalesce(s.location_type, 0) IN (0, 1)
      AND station.stop_id IS NULL
      AND gtfs.search_text(s.stop_name) <> '';
$$;

-- Versions imported before now.
DO $$
DECLARE
    v bigint;
BEGIN
    FOR v IN
        SELECT feed_version_id FROM transit.feed_versions
        WHERE to_regclass('gtfs.stop_times_v' || feed_version_id) IS NOT NULL
        ORDER BY feed_version_id
    LOOP
        PERFORM gtfs.create_version_partitions(v);
        PERFORM gtfs.build_stop_routes(v);
        PERFORM gtfs.build_stop_search(v);
    END LOOP;
END;
$$;
ANALYZE gtfs.stop_routes;
ANALYZE gtfs.stop_search;
