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

INSERT INTO transit.static_fetch_state AS s (
    feed_id, etag, last_modified, last_checked_at, last_changed_at, last_outcome, consecutive_failures, last_error)
SELECT f.feed_id, @ETag, @LastModified, @LastCheckedAt, @LastChangedAt, @LastOutcome, @ConsecutiveFailures, @LastError
FROM transit.feeds f
WHERE f.feed_id = @FeedId
ON CONFLICT (feed_id) DO UPDATE
SET etag = EXCLUDED.etag,
    last_modified = EXCLUDED.last_modified,
    last_checked_at = EXCLUDED.last_checked_at,
    last_changed_at = EXCLUDED.last_changed_at,
    last_outcome = EXCLUDED.last_outcome,
    consecutive_failures = EXCLUDED.consecutive_failures,
    last_error = EXCLUDED.last_error;
