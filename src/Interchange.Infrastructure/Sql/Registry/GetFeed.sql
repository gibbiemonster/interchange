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

SELECT feed_id                                          AS FeedId,
       org_id                                           AS OrgId,
       slug,
       name,
       static_url                                       AS StaticUrl,
       refresh_mode                                     AS RefreshMode,
       extract(epoch FROM refresh_interval)::double precision    AS RefreshIntervalSeconds,
       agency_filter                                    AS AgencyFilter,
       quirks,
       auth::text                                       AS Auth,
       import_gate_overrides::text                      AS ImportGateOverrides,
       extract(epoch FROM staleness_threshold)::double precision AS StalenessThresholdSeconds,
       enabled,
       active_version_id                                AS ActiveVersionId,
       xmin::text::bigint                               AS Xmin
FROM transit.feeds
WHERE feed_id = @id;
