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

-- The lines drawn on a map, cut into the stretch between each pair of neighbouring stations. Agencies publish a shape per trip pattern,
-- with each direction on its own track and nothing in common between lines; here everything between two stations shares one path.

CREATE TABLE gtfs.map_segments (
    feed_version_id bigint  NOT NULL,
    route_id        text    NOT NULL,
    from_stop       text    NOT NULL,
    to_stop         text    NOT NULL,
    trips           integer NOT NULL,
    path            geometry(LineString, 4326) NOT NULL,
    PRIMARY KEY (feed_version_id, route_id, from_stop, to_stop)
) PARTITION BY LIST (feed_version_id);
CREATE INDEX map_segments_path ON gtfs.map_segments USING gist (path);

-- Everything but buses, coaches, planes and taxis. A city's buses would cover its map.
CREATE FUNCTION gtfs.is_drawn(p_route_type integer) RETURNS boolean
LANGUAGE sql IMMUTABLE PARALLEL SAFE AS $$
    SELECT coalesce(p_route_type IN (0, 1, 2, 4, 5, 6, 7, 12)
        OR p_route_type BETWEEN 100 AND 199 OR p_route_type BETWEEN 400 AND 499
        OR p_route_type BETWEEN 900 AND 1099 OR p_route_type BETWEEN 1200 AND 1499, false);
$$;

-- Needs shape_lines.
CREATE FUNCTION gtfs.build_map_segments(p_version bigint) RETURNS void
LANGUAGE sql SET jit = off AS $$
    WITH variants AS MATERIALIZED (
        -- One trip can speak for every other on the same shape. Without shapes, one per destination.
        SELECT t.route_id, t.shape_id, min(t.trip_id) AS trip_id, count(*) AS trips
        FROM gtfs.trips t
        JOIN gtfs.routes r ON r.feed_version_id = p_version AND r.route_id = t.route_id
        WHERE t.feed_version_id = p_version AND gtfs.is_drawn(r.route_type)
        GROUP BY t.route_id, t.shape_id, CASE WHEN t.shape_id IS NULL THEN concat(t.direction_id, ' ', t.trip_headsign) END
    ),
    calls AS (
        SELECT v.route_id, v.shape_id, v.trip_id, v.trips, st.stop_sequence,
               coalesce(station.stop_id, s.stop_id) AS stop_id, s.location::geometry AS at
        FROM variants v
        -- OFFSET 0 keeps this one lookup per trip. Joined freely, it reads every stop time of the feed.
        CROSS JOIN LATERAL (
            SELECT stop_id, stop_sequence FROM gtfs.stop_times
            WHERE feed_version_id = p_version AND trip_id = v.trip_id
            OFFSET 0
        ) st
        JOIN gtfs.stops s ON s.feed_version_id = p_version AND s.stop_id = st.stop_id AND s.location IS NOT NULL
        LEFT JOIN gtfs.stops station ON station.feed_version_id = p_version AND station.stop_id = s.parent_station
    ),
    hops AS (
        SELECT c.*, lead(c.stop_id) OVER trip AS next_id, lead(c.at) OVER trip AS next_at
        FROM calls c
        WINDOW trip AS (PARTITION BY c.route_id, c.trip_id ORDER BY c.stop_sequence)
    ),
    pairs AS (
        SELECT route_id, least(stop_id, next_id) AS from_stop, greatest(stop_id, next_id) AS to_stop, sum(trips) AS trips
        FROM hops
        WHERE next_id <> stop_id
        GROUP BY 1, 2, 3
    ),
    -- Every line between two stations takes the busiest one's path, so shared track is drawn as shared.
    chosen AS (
        SELECT DISTINCT ON (least(h.stop_id, h.next_id), greatest(h.stop_id, h.next_id))
               h.stop_id, h.next_id, h.at, h.next_at, h.trips, h.shape_id
        FROM hops h
        WHERE h.next_id <> h.stop_id
        ORDER BY least(h.stop_id, h.next_id), greatest(h.stop_id, h.next_id), h.trips DESC, h.shape_id, h.stop_sequence
    ),
    located AS MATERIALIZED (
        SELECT c.*, l.geom::geometry AS line,
               ST_LineLocatePoint(l.geom::geometry, c.at) AS starts, ST_LineLocatePoint(l.geom::geometry, c.next_at) AS ends
        FROM chosen c
        LEFT JOIN gtfs.shape_lines l ON l.feed_version_id = p_version AND l.shape_id = c.shape_id
    ),
    cut AS MATERIALIZED (
        SELECT l.*, CASE WHEN l.starts < l.ends THEN ST_LineSubstring(l.line, l.starts, l.ends) END AS part
        FROM located l
    ),
    -- A shape that passes a station twice can be cut in the wrong place. Straight is better than a tour of the city.
    drawn AS (
        SELECT stop_id, next_id, trips,
               CASE WHEN part IS NOT NULL
                     AND ST_Length(part::geography) <= 3 * ST_Distance(at::geography, next_at::geography) + 300
                     AND ST_Distance(ST_StartPoint(part)::geography, at::geography) < 500
                     AND ST_Distance(ST_EndPoint(part)::geography, next_at::geography) < 500
                    THEN ST_SimplifyPreserveTopology(part, 0.00003)
                    ELSE ST_MakeLine(at, next_at) END AS path
        FROM cut
    ),
    -- Where the marker goes: on the track, and the same spot for every line.
    marks AS (
        SELECT DISTINCT ON (stop_id) stop_id, at
        FROM (
            SELECT stop_id, trips, ST_StartPoint(path) AS at FROM drawn
            UNION ALL
            SELECT next_id, trips, ST_EndPoint(path) FROM drawn
        ) ends
        ORDER BY stop_id, trips DESC, at
    ),
    joined AS (
        SELECT d.stop_id, d.next_id, ST_SetPoint(ST_SetPoint(d.path, 0, a.at), -1, b.at) AS path
        FROM drawn d
        JOIN marks a ON a.stop_id = d.stop_id
        JOIN marks b ON b.stop_id = d.next_id
    )
    INSERT INTO gtfs.map_segments (feed_version_id, route_id, from_stop, to_stop, trips, path)
    SELECT p_version, p.route_id, p.from_stop, p.to_stop, least(p.trips, 2147483647)::integer,
           CASE WHEN j.stop_id = p.from_stop THEN j.path ELSE ST_Reverse(j.path) END
    FROM pairs p
    JOIN joined j ON least(j.stop_id, j.next_id) = p.from_stop AND greatest(j.stop_id, j.next_id) = p.to_stop;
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
        PERFORM gtfs.build_map_segments(v);
    END LOOP;
END;
$$;
ANALYZE gtfs.map_segments;
