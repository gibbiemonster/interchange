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

SELECT f.feed_id                                              AS FeedId,
       f.slug                                                 AS Slug,
       extract(epoch FROM f.refresh_interval)::double precision AS RefreshIntervalSeconds,
       s.feed_id IS NOT NULL                                  AS HasState,
       s.etag                                                 AS ETag,
       s.last_modified                                        AS LastModified,
       s.last_checked_at                                      AS LastCheckedAt,
       s.last_changed_at                                      AS LastChangedAt,
       s.last_outcome                                         AS LastOutcome,
       coalesce(s.consecutive_failures, 0)                    AS ConsecutiveFailures,
       s.last_error                                           AS LastError
FROM transit.feeds f
LEFT JOIN transit.static_fetch_state s ON s.feed_id = f.feed_id
WHERE f.enabled
  AND f.refresh_mode = 'interval'
  AND f.refresh_interval IS NOT NULL
  AND f.static_url IS NOT NULL
ORDER BY f.slug COLLATE "C";
