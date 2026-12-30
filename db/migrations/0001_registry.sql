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


CREATE EXTENSION IF NOT EXISTS postgis;
CREATE EXTENSION IF NOT EXISTS pg_trgm;

CREATE SCHEMA IF NOT EXISTS transit;
CREATE SCHEMA IF NOT EXISTS gtfs;


CREATE FUNCTION transit.touch_updated_at() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    NEW.updated_at := now();
    RETURN NEW;
END;
$$;


CREATE TABLE transit.orgs (
    org_id      bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    slug        text NOT NULL UNIQUE,
    name        text NOT NULL,
    region      text,
    website     text,
    attribution text,
    created_at  timestamptz NOT NULL DEFAULT now(),
    updated_at  timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE transit.feeds (
    feed_id              bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    org_id               bigint NOT NULL REFERENCES transit.orgs (org_id),
    slug                 text NOT NULL UNIQUE CHECK (slug ~ '^[a-z0-9][a-z0-9-]*$'),
    name                 text NOT NULL,
    static_url           text,
    refresh_mode         text NOT NULL DEFAULT 'manual' CHECK (refresh_mode IN ('interval', 'manual')),
    refresh_interval     interval,
    adapter              text NOT NULL DEFAULT 'gtfs-rt',
    adapter_config       jsonb NOT NULL DEFAULT '{}',
    auth                 jsonb NOT NULL DEFAULT '{}',
    import_gate_overrides jsonb NOT NULL DEFAULT '{}' CHECK (jsonb_typeof(import_gate_overrides) = 'object'),
    agency_filter        text[],
    staleness_threshold  interval NOT NULL DEFAULT '3 minutes',
    enabled              boolean NOT NULL DEFAULT true,
    active_version_id    bigint NULL,
    created_at           timestamptz NOT NULL DEFAULT now(),
    updated_at           timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX feeds_org_id_idx ON transit.feeds (org_id);

ALTER TABLE transit.feeds ADD CONSTRAINT feeds_auth_shape CHECK (coalesce(
    CASE WHEN jsonb_typeof(auth) <> 'object' THEN false
         WHEN auth = '{}'::jsonb THEN true
         ELSE auth ?& ARRAY['kind', 'name', 'secret']
              AND auth - 'kind' - 'name' - 'secret' = '{}'::jsonb
              AND jsonb_typeof(auth -> 'kind') = 'string'
              AND auth ->> 'kind' IN ('header', 'query')
              AND jsonb_typeof(auth -> 'name') = 'string'
              AND jsonb_typeof(auth -> 'secret') = 'string'
    END, false));

CREATE TABLE transit.feed_realtime_sources (
    source_id     bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    feed_id       bigint NOT NULL REFERENCES transit.feeds (feed_id) ON DELETE CASCADE,
    kinds         text[] NOT NULL
                  CHECK (cardinality(kinds) > 0
                         AND kinds <@ ARRAY['trip_updates', 'vehicle_positions', 'alerts']::text[]),
    url           text NOT NULL,
    poll_seconds  integer NOT NULL DEFAULT 30,
    enabled       boolean NOT NULL DEFAULT true,
    created_at    timestamptz NOT NULL DEFAULT now(),
    updated_at    timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX feed_realtime_sources_feed_id_idx ON transit.feed_realtime_sources (feed_id);

CREATE TABLE transit.feed_secrets (
    feed_id     bigint NOT NULL REFERENCES transit.feeds (feed_id) ON DELETE CASCADE,
    name        text NOT NULL,
    value       text NOT NULL,
    updated_at  timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (feed_id, name)
);

CREATE TABLE transit.feed_versions (
    feed_version_id    bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    feed_id            bigint NOT NULL REFERENCES transit.feeds (feed_id) ON DELETE CASCADE,
    sha256             text NOT NULL,
    source             text NOT NULL CHECK (source IN ('url', 'upload')),
    source_url         text,
    fetched_at         timestamptz NOT NULL DEFAULT now(),
    imported_at        timestamptz,
    activated_at       timestamptz,
    status             text NOT NULL
                       CHECK (status IN ('loading', 'ready', 'active', 'superseded', 'failed', 'dropped')),
    timezone           text,
    feed_start_date    date,
    feed_end_date      date,
    service_start_date date,
    service_end_date   date,
    stats              jsonb NOT NULL DEFAULT '{}',
    error              text
);
CREATE INDEX feed_versions_feed_sha_idx ON transit.feed_versions (feed_id, sha256);

ALTER TABLE transit.feeds
    ADD CONSTRAINT feeds_active_version_fk
    FOREIGN KEY (active_version_id) REFERENCES transit.feed_versions (feed_version_id)
    DEFERRABLE INITIALLY DEFERRED;

CREATE TABLE transit.feed_version_issues (
    issue_id         bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    feed_version_id  bigint NOT NULL REFERENCES transit.feed_versions (feed_version_id) ON DELETE CASCADE,
    file             text,
    row_number       bigint NULL,
    column_name      text NULL,
    severity         text NOT NULL CHECK (severity IN ('info', 'warning', 'error')),
    code             text NOT NULL,
    message          text NOT NULL,
    occurrences      integer NOT NULL DEFAULT 1
);
CREATE INDEX feed_version_issues_version_idx ON transit.feed_version_issues (feed_version_id);

CREATE TABLE transit.api_clients (
    client_id   bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    name        text NOT NULL UNIQUE,
    key_hash    text NOT NULL,
    enabled     boolean NOT NULL DEFAULT true,
    created_at  timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE transit.audit_log (
    audit_id   bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    at         timestamptz NOT NULL DEFAULT now(),
    actor      text NOT NULL,
    entity     text NOT NULL,
    entity_id  text,
    action     text NOT NULL CHECK (action IN ('INSERT', 'UPDATE', 'DELETE')),
    before     jsonb,
    after      jsonb
);
CREATE INDEX audit_log_entity_idx ON transit.audit_log (entity, entity_id, at);


CREATE TRIGGER orgs_touch BEFORE UPDATE ON transit.orgs
    FOR EACH ROW EXECUTE FUNCTION transit.touch_updated_at();
CREATE TRIGGER feeds_touch BEFORE UPDATE ON transit.feeds
    FOR EACH ROW EXECUTE FUNCTION transit.touch_updated_at();
CREATE TRIGGER feed_realtime_sources_touch BEFORE UPDATE ON transit.feed_realtime_sources
    FOR EACH ROW EXECUTE FUNCTION transit.touch_updated_at();
CREATE TRIGGER feed_secrets_touch BEFORE UPDATE ON transit.feed_secrets
    FOR EACH ROW EXECUTE FUNCTION transit.touch_updated_at();


CREATE FUNCTION transit.audit_trigger() RETURNS trigger
LANGUAGE plpgsql AS $$
DECLARE
    v_before jsonb := CASE WHEN TG_OP IN ('UPDATE', 'DELETE') THEN to_jsonb(OLD) END;
    v_after  jsonb := CASE WHEN TG_OP IN ('INSERT', 'UPDATE') THEN to_jsonb(NEW) END;
    v_row    jsonb := coalesce(v_after, v_before);
    v_id     text;
BEGIN
    SELECT string_agg(v_row ->> k, ':' ORDER BY ord)
      INTO v_id
      FROM unnest(TG_ARGV) WITH ORDINALITY AS t(k, ord);

    IF TG_TABLE_NAME = 'feed_secrets' THEN
        IF v_before IS NOT NULL THEN v_before := jsonb_set(v_before, '{value}', '"[redacted]"'); END IF;
        IF v_after  IS NOT NULL THEN v_after  := jsonb_set(v_after,  '{value}', '"[redacted]"'); END IF;
    ELSIF TG_TABLE_NAME = 'api_clients' THEN
        IF v_before IS NOT NULL THEN v_before := jsonb_set(v_before, '{key_hash}', '"[redacted]"'); END IF;
        IF v_after  IS NOT NULL THEN v_after  := jsonb_set(v_after,  '{key_hash}', '"[redacted]"'); END IF;
    END IF;

    INSERT INTO transit.audit_log (actor, entity, entity_id, action, before, after)
    VALUES (coalesce(nullif(current_setting('app.actor', true), ''), current_user),
            TG_TABLE_NAME, v_id, TG_OP, v_before, v_after);

    RETURN NULL;
END;
$$;

CREATE TRIGGER orgs_audit AFTER INSERT OR UPDATE OR DELETE ON transit.orgs
    FOR EACH ROW EXECUTE FUNCTION transit.audit_trigger('org_id');
CREATE TRIGGER feeds_audit AFTER INSERT OR UPDATE OR DELETE ON transit.feeds
    FOR EACH ROW EXECUTE FUNCTION transit.audit_trigger('feed_id');
CREATE TRIGGER feed_realtime_sources_audit AFTER INSERT OR UPDATE OR DELETE ON transit.feed_realtime_sources
    FOR EACH ROW EXECUTE FUNCTION transit.audit_trigger('source_id');
CREATE TRIGGER feed_secrets_audit AFTER INSERT OR UPDATE OR DELETE ON transit.feed_secrets
    FOR EACH ROW EXECUTE FUNCTION transit.audit_trigger('feed_id', 'name');
CREATE TRIGGER api_clients_audit AFTER INSERT OR UPDATE OR DELETE ON transit.api_clients
    FOR EACH ROW EXECUTE FUNCTION transit.audit_trigger('client_id');
