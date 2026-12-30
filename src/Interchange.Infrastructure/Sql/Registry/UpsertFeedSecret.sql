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

INSERT INTO transit.feed_secrets (feed_id, name, value)
VALUES (@FeedId, @Name, @Value)
ON CONFLICT (feed_id, name) DO UPDATE SET value = EXCLUDED.value
WHERE transit.feed_secrets.value IS DISTINCT FROM EXCLUDED.value;
