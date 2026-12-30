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

SELECT source_id             AS SourceId,
       feed_id               AS FeedId,
       last_attempt_at       AS LastAttemptAt,
       last_success_at       AS LastSuccessAt,
       last_header_timestamp AS LastHeaderTimestamp,
       last_entity_count     AS LastEntityCount,
       consecutive_failures  AS ConsecutiveFailures,
       last_error            AS LastError
FROM transit.realtime_poll_status
WHERE feed_id = @FeedId
ORDER BY source_id;
