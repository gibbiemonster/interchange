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

UPDATE transit.feed_versions
SET imported_at = @ImportedAt,
    activated_at = @ActivatedAt,
    status = @Status,
    timezone = @Timezone,
    feed_start_date = @FeedStartDate::date,
    feed_end_date = @FeedEndDate::date,
    service_start_date = @ServiceStartDate::date,
    service_end_date = @ServiceEndDate::date,
    stats = @Stats::jsonb,
    error = @Error
WHERE feed_version_id = @FeedVersionId
  AND xmin::text::bigint = @ExpectedXmin
RETURNING xmin::text::bigint;
