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


CREATE TABLE transit.static_fetch_state (
    feed_id              bigint PRIMARY KEY REFERENCES transit.feeds (feed_id) ON DELETE CASCADE,
    etag                 text,
    last_modified        text,
    last_checked_at      timestamptz NOT NULL,
    last_changed_at      timestamptz,
    last_outcome         text NOT NULL
                         CHECK (last_outcome IN ('imported', 'unchanged', 'not_modified', 'fetch_failed', 'import_failed')),
    consecutive_failures integer NOT NULL DEFAULT 0 CHECK (consecutive_failures >= 0),
    last_error           text
);
