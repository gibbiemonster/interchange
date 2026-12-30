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

SELECT r.request_id AS RequestId, r.feed_id AS FeedId, f.slug AS Slug, r.kind AS Kind, r.archive_sha256 AS ArchiveSha256,
       r.requested_by AS RequestedBy, r.requested_at AS RequestedAt
FROM transit.static_import_requests r
JOIN transit.feeds f ON f.feed_id = r.feed_id
ORDER BY r.request_id;
