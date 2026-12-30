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

SELECT a.audit_id  AS AuditId,
       a.at        AS At,
       a.actor     AS Actor,
       a.entity    AS Entity,
       a.entity_id AS EntityId,
       a.action    AS Action,
       jsonb_pretty(CASE WHEN a.action = 'UPDATE' THEN d.before ELSE a.before END) AS Before,
       jsonb_pretty(CASE WHEN a.action = 'UPDATE' THEN d.after ELSE a.after END)   AS After
FROM transit.audit_log a
LEFT JOIN LATERAL (
    SELECT jsonb_object_agg(b.key, b.value) AS before,
           jsonb_object_agg(b.key, coalesce(a.after -> b.key, 'null'::jsonb)) AS after
    FROM jsonb_each(a.before) b
    WHERE b.value IS DISTINCT FROM a.after -> b.key
) d ON a.action = 'UPDATE'
WHERE (@Entity::text IS NULL OR a.entity = @Entity)
  AND (@Actor::text IS NULL OR a.actor = @Actor)
  AND (@BeforeId::bigint IS NULL OR a.audit_id < @BeforeId)
ORDER BY a.audit_id DESC
LIMIT @Limit;
