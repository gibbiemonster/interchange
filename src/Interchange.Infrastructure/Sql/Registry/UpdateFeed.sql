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

WITH v AS (
    SELECT @Name::text                                                        AS name,
           @StaticUrl::text                                                   AS static_url,
           @RefreshMode::text                                                 AS refresh_mode,
           make_interval(secs => @RefreshIntervalSeconds::double precision)   AS refresh_interval,
           @AgencyFilter::text[]                                              AS agency_filter,
           @Quirks::text                                                      AS quirks,
           @Auth::jsonb                                                       AS auth,
           @ImportGateOverrides::jsonb                                        AS import_gate_overrides,
           make_interval(secs => @StalenessThresholdSeconds::double precision) AS staleness_threshold,
           @Enabled::boolean                                                  AS enabled,
           @ActiveVersionId::bigint                                           AS active_version_id
)
UPDATE transit.feeds f
SET name = v.name,
    static_url = v.static_url,
    refresh_mode = v.refresh_mode,
    refresh_interval = v.refresh_interval,
    agency_filter = v.agency_filter,
    quirks = v.quirks,
    auth = v.auth,
    import_gate_overrides = v.import_gate_overrides,
    staleness_threshold = v.staleness_threshold,
    enabled = v.enabled,
    active_version_id = v.active_version_id
FROM v
WHERE f.feed_id = @FeedId
  AND f.xmin::text::bigint = @ExpectedXmin
  AND (f.name, f.static_url, f.refresh_mode, f.refresh_interval, f.agency_filter, f.quirks,
       f.auth, f.import_gate_overrides, f.staleness_threshold, f.enabled, f.active_version_id)
      IS DISTINCT FROM
      (v.name, v.static_url, v.refresh_mode, v.refresh_interval, v.agency_filter, v.quirks,
       v.auth, v.import_gate_overrides, v.staleness_threshold, v.enabled, v.active_version_id)
RETURNING f.xmin::text::bigint;
