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

SELECT f.feed_id                                                 AS FeedId,
       f.slug                                                    AS Slug,
       f.name                                                    AS Name,
       o.slug                                                    AS OrgSlug,
       f.enabled                                                 AS Enabled,
       f.refresh_mode                                            AS RefreshMode,
       extract(epoch FROM f.refresh_interval)::double precision    AS RefreshIntervalSeconds,
       extract(epoch FROM f.staleness_threshold)::double precision AS StalenessSeconds,
       f.active_version_id                                       AS ActiveVersionId,
       a.service_end_date                                        AS ServiceEndDate,
       greatest(v.last_fetched_at, CASE WHEN s.consecutive_failures = 0 THEN s.last_checked_at END) AS LastRefreshedAt,
       s.last_outcome                                            AS LastOutcome,
       coalesce(s.consecutive_failures, 0)                       AS ConsecutiveFailures,
       s.last_error                                              AS LastError
FROM transit.feeds f
JOIN transit.orgs o ON o.org_id = f.org_id
LEFT JOIN transit.feed_versions a ON a.feed_version_id = f.active_version_id
LEFT JOIN transit.static_fetch_state s ON s.feed_id = f.feed_id
LEFT JOIN LATERAL (
    SELECT max(fv.fetched_at) AS last_fetched_at
    FROM transit.feed_versions fv
    WHERE fv.feed_id = f.feed_id
      AND fv.status IN ('ready', 'active', 'superseded')
) v ON true
ORDER BY f.slug COLLATE "C";
