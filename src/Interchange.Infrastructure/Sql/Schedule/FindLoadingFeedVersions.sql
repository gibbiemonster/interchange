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

SELECT feed_version_id    AS FeedVersionId,
       feed_id            AS FeedId,
       sha256,
       source,
       source_url         AS SourceUrl,
       fetched_at         AS FetchedAt,
       imported_at        AS ImportedAt,
       activated_at       AS ActivatedAt,
       status,
       timezone,
       feed_start_date    AS FeedStartDate,
       feed_end_date      AS FeedEndDate,
       service_start_date AS ServiceStartDate,
       service_end_date   AS ServiceEndDate,
       stats::text        AS Stats,
       error,
       xmin::text::bigint AS Xmin
FROM transit.feed_versions
WHERE feed_id = @feedId
  AND status = 'loading'
ORDER BY feed_version_id;
