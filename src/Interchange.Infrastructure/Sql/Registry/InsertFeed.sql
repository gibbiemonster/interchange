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

INSERT INTO transit.feeds (
    org_id, slug, name, static_url, refresh_mode, refresh_interval, agency_filter,
    quirks, auth, import_gate_overrides, staleness_threshold, enabled, active_version_id)
VALUES (
    @OrgId, @Slug, @Name, @StaticUrl, @RefreshMode,
    make_interval(secs => @RefreshIntervalSeconds::double precision),
    @AgencyFilter::text[],
    @Quirks, @Auth::jsonb, @ImportGateOverrides::jsonb,
    make_interval(secs => @StalenessThresholdSeconds::double precision),
    @Enabled, @ActiveVersionId)
RETURNING feed_id AS FeedId, xmin::text::bigint AS Xmin;
