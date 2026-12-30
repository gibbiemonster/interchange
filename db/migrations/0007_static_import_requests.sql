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


CREATE TABLE transit.static_import_requests (
    request_id     bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    feed_id        bigint NOT NULL REFERENCES transit.feeds (feed_id) ON DELETE CASCADE,
    kind           text NOT NULL CHECK (kind IN ('refresh', 'upload')),
    archive_sha256 text CHECK (archive_sha256 ~ '^[0-9a-f]{64}$'),
    requested_by   text NOT NULL,
    requested_at   timestamptz NOT NULL,
    CHECK ((kind = 'upload') = (archive_sha256 IS NOT NULL))
);

CREATE INDEX static_import_requests_feed_idx ON transit.static_import_requests (feed_id, request_id);

CREATE FUNCTION transit.notify_static_import_requested() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    PERFORM pg_notify('static_import_requested', NEW.feed_id::text);
    RETURN NULL;
END;
$$;

CREATE TRIGGER static_import_requests_notify AFTER INSERT ON transit.static_import_requests
    FOR EACH ROW EXECUTE FUNCTION transit.notify_static_import_requested();
