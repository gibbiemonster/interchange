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

SELECT feed_id              AS FeedId,
       etag                 AS ETag,
       last_modified        AS LastModified,
       last_checked_at      AS LastCheckedAt,
       last_changed_at      AS LastChangedAt,
       last_outcome         AS LastOutcome,
       consecutive_failures AS ConsecutiveFailures,
       last_error           AS LastError
FROM transit.static_fetch_state
WHERE feed_id = @FeedId;
