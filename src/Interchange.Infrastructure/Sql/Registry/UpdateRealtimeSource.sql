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

UPDATE transit.feed_realtime_sources
SET kinds = @Kinds::text[], url = @Url, poll_seconds = @PollSeconds, enabled = @Enabled
WHERE source_id = @SourceId
  AND feed_id = @FeedId
  AND (kinds, url, poll_seconds, enabled) IS DISTINCT FROM (@Kinds::text[], @Url::text, @PollSeconds::integer, @Enabled::boolean);
