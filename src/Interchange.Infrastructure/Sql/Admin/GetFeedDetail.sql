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
       f.static_url                                              AS StaticUrl,
       f.refresh_mode                                            AS RefreshMode,
       extract(epoch FROM f.refresh_interval)::double precision    AS RefreshIntervalSeconds,
       f.agency_filter                                           AS AgencyFilter,
       f.quirks                                                  AS Quirks,
       f.auth::text                                              AS Auth,
       f.import_gate_overrides::text                             AS ImportGateOverrides,
       extract(epoch FROM f.staleness_threshold)::double precision AS StalenessSeconds,
       f.enabled                                                 AS Enabled,
       f.active_version_id                                       AS ActiveVersionId,
       f.xmin::text::bigint                                      AS Xmin,
       s.last_checked_at                                         AS LastCheckedAt,
       s.last_outcome                                            AS LastOutcome,
       coalesce(s.consecutive_failures, 0)                       AS ConsecutiveFailures,
       s.last_error                                              AS LastError
FROM transit.feeds f
LEFT JOIN transit.static_fetch_state s ON s.feed_id = f.feed_id
WHERE f.feed_id = @FeedId;
