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

SELECT f.feed_id                                               AS FeedId,
       f.slug                                                  AS Slug,
       f.name                                                  AS Name,
       f.org_id                                                AS OrgId,
       o.slug                                                  AS OrgSlug,
       f.enabled                                               AS Enabled,
       f.refresh_mode                                          AS RefreshMode,
       f.quirks                                                AS Quirks,
       f.active_version_id                                     AS ActiveVersionId,
       v.timezone                                              AS Timezone,
       v.sha256                                                AS ActiveArchive,
       v.activated_at                                          AS ActivatedAt,
       v.service_start_date                                    AS ServiceStartDate,
       v.service_end_date                                      AS ServiceEndDate,
       extract(epoch FROM f.staleness_threshold)::double precision AS StalenessSeconds
FROM transit.feeds f
JOIN transit.orgs o ON o.org_id = f.org_id
LEFT JOIN transit.feed_versions v ON v.feed_version_id = f.active_version_id
ORDER BY f.slug COLLATE "C";
