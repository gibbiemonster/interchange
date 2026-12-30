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

INSERT INTO transit.feed_versions (
    feed_id, sha256, source, source_url, fetched_at, imported_at, activated_at, status,
    timezone, feed_start_date, feed_end_date, service_start_date, service_end_date, stats, error)
VALUES (
    @FeedId, @Sha256, @Source, @SourceUrl, @FetchedAt, @ImportedAt, @ActivatedAt, @Status,
    @Timezone, @FeedStartDate::date, @FeedEndDate::date, @ServiceStartDate::date, @ServiceEndDate::date,
    @Stats::jsonb, @Error)
RETURNING feed_version_id AS FeedVersionId, xmin::text::bigint AS Xmin;
