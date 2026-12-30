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

SELECT r.feed_id                           AS FeedId,
       r.source_id                         AS SourceId,
       r.kinds                             AS Kinds,
       r.url                               AS Url,
       r.enabled                           AS Enabled,
       r.poll_seconds                      AS PollSeconds,
       p.last_success_at                   AS LastSuccessAt,
       p.last_header_timestamp             AS LastHeaderTimestamp,
       coalesce(p.consecutive_failures, 0) AS ConsecutiveFailures,
       p.last_error                        AS LastError
FROM transit.feed_realtime_sources r
LEFT JOIN transit.realtime_poll_status p ON p.source_id = r.source_id
WHERE @FeedId::bigint IS NULL OR r.feed_id = @FeedId
ORDER BY r.feed_id, r.source_id;
