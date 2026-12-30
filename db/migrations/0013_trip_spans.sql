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

-- Where each trip starts and ends. A departure board asked stop_times for this three times per row it showed;
-- like the routes at a stop, it never changes within a feed version, so it's worked out once per import.
CREATE TABLE gtfs.trip_spans (
    feed_version_id bigint  NOT NULL,
    trip_id         text    NOT NULL,
    first_sequence  integer NOT NULL,
    last_sequence   integer NOT NULL,
    -- When it's at its first stop, for the trips that say.
    first_time      integer,
    PRIMARY KEY (feed_version_id, trip_id)
) PARTITION BY LIST (feed_version_id);

CREATE FUNCTION gtfs.build_trip_spans(p_version bigint) RETURNS void
LANGUAGE sql AS $$
    INSERT INTO gtfs.trip_spans (feed_version_id, trip_id, first_sequence, last_sequence, first_time)
    SELECT p_version, b.trip_id, b.first_sequence, b.last_sequence, coalesce(f.departure_time, f.arrival_time)
    FROM (
        SELECT trip_id, min(stop_sequence) AS first_sequence, max(stop_sequence) AS last_sequence
        FROM gtfs.stop_times
        WHERE feed_version_id = p_version
        GROUP BY trip_id
    ) b
    JOIN gtfs.stop_times f ON f.feed_version_id = p_version AND f.trip_id = b.trip_id AND f.stop_sequence = b.first_sequence;
$$;

-- A new version's tables have no statistics until autovacuum gets to them, and what's built from them right after
-- loading is planned without any. Autovacuum doesn't look at a partitioned table's partitions any sooner for being new.
CREATE FUNCTION gtfs.analyze_version(p_version bigint) RETURNS void
LANGUAGE plpgsql AS $$
DECLARE
    part record;
BEGIN
    FOR part IN
        SELECT c.relname
        FROM pg_partitioned_table pt
        JOIN pg_class p ON p.oid = pt.partrelid
        JOIN pg_inherits i ON i.inhparent = p.oid
        JOIN pg_class c ON c.oid = i.inhrelid
        WHERE p.relnamespace = 'gtfs'::regnamespace
          AND c.relname = p.relname || '_v' || p_version
        ORDER BY c.relname
    LOOP
        EXECUTE format('ANALYZE gtfs.%I', part.relname);
    END LOOP;
END;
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
        PERFORM gtfs.build_trip_spans(v);
    END LOOP;
END;
$$;
ANALYZE gtfs.trip_spans;
