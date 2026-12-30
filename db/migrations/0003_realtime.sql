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



CREATE FUNCTION transit.notify_feeds_changed() RETURNS trigger
LANGUAGE plpgsql AS $$
DECLARE
    v_slug text;
BEGIN
    IF TG_TABLE_NAME = 'feeds' THEN
        IF TG_OP IN ('UPDATE', 'DELETE') THEN
            PERFORM pg_notify('feeds_changed', OLD.slug);
        END IF;
        IF TG_OP = 'INSERT' OR (TG_OP = 'UPDATE' AND NEW.slug IS DISTINCT FROM OLD.slug) THEN
            PERFORM pg_notify('feeds_changed', NEW.slug);
        END IF;
    ELSE
        FOR v_slug IN
            SELECT f.slug
            FROM transit.feeds f
            WHERE f.feed_id IN (CASE WHEN TG_OP IN ('UPDATE', 'DELETE') THEN OLD.feed_id END,
                                CASE WHEN TG_OP IN ('INSERT', 'UPDATE') THEN NEW.feed_id END)
        LOOP
            PERFORM pg_notify('feeds_changed', v_slug);
        END LOOP;
    END IF;
    RETURN NULL;
END;
$$;

CREATE TRIGGER feeds_notify AFTER INSERT OR UPDATE OR DELETE ON transit.feeds
    FOR EACH ROW EXECUTE FUNCTION transit.notify_feeds_changed();
CREATE TRIGGER feed_realtime_sources_notify AFTER INSERT OR UPDATE OR DELETE ON transit.feed_realtime_sources
    FOR EACH ROW EXECUTE FUNCTION transit.notify_feeds_changed();


CREATE TABLE transit.realtime_poll_status (
    source_id             bigint PRIMARY KEY REFERENCES transit.feed_realtime_sources (source_id) ON DELETE CASCADE,
    feed_id               bigint NOT NULL REFERENCES transit.feeds (feed_id) ON DELETE CASCADE,
    last_attempt_at       timestamptz NOT NULL,
    last_success_at       timestamptz,
    last_header_timestamp timestamptz,
    last_entity_count     integer CHECK (last_entity_count >= 0),
    consecutive_failures  integer NOT NULL DEFAULT 0 CHECK (consecutive_failures >= 0),
    last_error            text
);
CREATE INDEX realtime_poll_status_feed_idx ON transit.realtime_poll_status (feed_id);
