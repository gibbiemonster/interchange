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

INSERT INTO transit.realtime_poll_status AS p
       (source_id, feed_id, last_attempt_at, last_success_at, last_header_timestamp, last_entity_count,
        consecutive_failures, last_error)
SELECT s.source_id, s.feed_id, u.last_attempt_at, u.last_success_at, u.last_header_timestamp, u.last_entity_count,
       u.consecutive_failures, u.last_error
FROM unnest(@SourceIds::bigint[],
            @LastAttemptAt::timestamptz[],
            @LastSuccessAt::timestamptz[],
            @LastHeaderTimestamp::timestamptz[],
            @LastEntityCount::integer[],
            @ConsecutiveFailures::integer[],
            @LastError::text[])
         AS u(source_id, last_attempt_at, last_success_at, last_header_timestamp, last_entity_count,
              consecutive_failures, last_error)
JOIN transit.feed_realtime_sources s ON s.source_id = u.source_id
ON CONFLICT (source_id) DO UPDATE
SET feed_id               = EXCLUDED.feed_id,
    last_attempt_at       = EXCLUDED.last_attempt_at,
    last_success_at       = EXCLUDED.last_success_at,
    last_header_timestamp = EXCLUDED.last_header_timestamp,
    last_entity_count     = EXCLUDED.last_entity_count,
    consecutive_failures  = EXCLUDED.consecutive_failures,
    last_error            = EXCLUDED.last_error;
