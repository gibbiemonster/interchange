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



CREATE TABLE gtfs.agency (
    feed_version_id bigint NOT NULL,
    agency_id       text,
    agency_name     text,
    agency_url      text,
    agency_timezone text,
    agency_lang     text,
    agency_phone    text,
    agency_fare_url text,
    agency_email    text,
    cemv_support    smallint,
    extras          jsonb
) PARTITION BY LIST (feed_version_id);
CREATE UNIQUE INDEX agency_key ON gtfs.agency (feed_version_id, agency_id) NULLS NOT DISTINCT;

CREATE TABLE gtfs.stops (
    feed_version_id     bigint NOT NULL,
    stop_id             text NOT NULL,
    stop_code           text,
    stop_name           text,
    tts_stop_name       text,
    stop_desc           text,
    stop_lat            double precision,
    stop_lon            double precision,
    zone_id             text,
    stop_url            text,
    location_type       smallint,
    parent_station      text,
    stop_timezone       text,
    wheelchair_boarding smallint,
    level_id            text,
    platform_code       text,
    stop_access         smallint,
    location            geography(Point, 4326) GENERATED ALWAYS AS (
        CASE WHEN stop_lat IS NOT NULL AND stop_lon IS NOT NULL
             THEN ST_SetSRID(ST_MakePoint(stop_lon, stop_lat), 4326)::geography END
    ) STORED,
    extras              jsonb,
    PRIMARY KEY (feed_version_id, stop_id)
) PARTITION BY LIST (feed_version_id);
CREATE INDEX stops_location_gist ON gtfs.stops USING gist (location);
CREATE INDEX stops_stop_name_trgm ON gtfs.stops USING gin (stop_name gin_trgm_ops);

CREATE TABLE gtfs.routes (
    feed_version_id     bigint NOT NULL,
    route_id            text NOT NULL,
    agency_id           text,
    route_short_name    text,
    route_long_name     text,
    route_desc          text,
    route_type          smallint,
    route_url           text,
    route_color         text,
    route_text_color    text,
    route_sort_order    integer,
    continuous_pickup   smallint,
    continuous_drop_off smallint,
    network_id          text,
    cemv_support        smallint,
    extras              jsonb,
    PRIMARY KEY (feed_version_id, route_id)
) PARTITION BY LIST (feed_version_id);

CREATE TABLE gtfs.trips (
    feed_version_id       bigint NOT NULL,
    route_id              text,
    service_id            text,
    trip_id               text NOT NULL,
    trip_headsign         text,
    trip_short_name       text,
    direction_id          smallint,
    block_id              text,
    shape_id              text,
    wheelchair_accessible smallint,
    bikes_allowed         smallint,
    cars_allowed          smallint,
    safe_duration_factor  double precision,
    safe_duration_offset  double precision,
    extras                jsonb,
    PRIMARY KEY (feed_version_id, trip_id)
) PARTITION BY LIST (feed_version_id);
CREATE INDEX trips_route ON gtfs.trips (feed_version_id, route_id);
CREATE INDEX trips_service ON gtfs.trips (feed_version_id, service_id);

CREATE TABLE gtfs.stop_times (
    feed_version_id              bigint NOT NULL,
    trip_id                      text NOT NULL,
    arrival_time                 integer,
    departure_time               integer,
    stop_id                      text,
    location_group_id            text,
    location_id                  text,
    stop_sequence                integer NOT NULL,
    stop_headsign                text,
    start_pickup_drop_off_window integer,
    end_pickup_drop_off_window   integer,
    pickup_type                  smallint,
    drop_off_type                smallint,
    continuous_pickup            smallint,
    continuous_drop_off          smallint,
    shape_dist_traveled          double precision,
    timepoint                    smallint,
    pickup_booking_rule_id       text,
    drop_off_booking_rule_id     text,
    extras                       jsonb,
    PRIMARY KEY (feed_version_id, trip_id, stop_sequence)
) PARTITION BY LIST (feed_version_id);
CREATE INDEX stop_times_stop_departure ON gtfs.stop_times (feed_version_id, stop_id, departure_time);


CREATE TABLE gtfs.calendar (
    feed_version_id bigint NOT NULL,
    service_id      text NOT NULL,
    monday          smallint,
    tuesday         smallint,
    wednesday       smallint,
    thursday        smallint,
    friday          smallint,
    saturday        smallint,
    sunday          smallint,
    start_date      date,
    end_date        date,
    extras          jsonb,
    PRIMARY KEY (feed_version_id, service_id)
) PARTITION BY LIST (feed_version_id);

CREATE TABLE gtfs.calendar_dates (
    feed_version_id bigint NOT NULL,
    service_id      text NOT NULL,
    date            date NOT NULL,
    exception_type  smallint,
    extras          jsonb,
    PRIMARY KEY (feed_version_id, service_id, date)
) PARTITION BY LIST (feed_version_id);


CREATE TABLE gtfs.fare_attributes (
    feed_version_id   bigint NOT NULL,
    fare_id           text NOT NULL,
    price             double precision,
    currency_type     text,
    payment_method    smallint,
    transfers         smallint,
    agency_id         text,
    transfer_duration integer,
    extras            jsonb,
    PRIMARY KEY (feed_version_id, fare_id)
) PARTITION BY LIST (feed_version_id);

CREATE TABLE gtfs.fare_rules (
    feed_version_id bigint NOT NULL,
    fare_id         text,
    route_id        text,
    origin_id       text,
    destination_id  text,
    contains_id     text,
    extras          jsonb
) PARTITION BY LIST (feed_version_id);


CREATE TABLE gtfs.timeframes (
    feed_version_id    bigint NOT NULL,
    timeframe_group_id text,
    start_time         integer,
    end_time           integer,
    service_id         text,
    extras             jsonb
) PARTITION BY LIST (feed_version_id);

CREATE TABLE gtfs.rider_categories (
    feed_version_id          bigint NOT NULL,
    rider_category_id        text NOT NULL,
    rider_category_name      text,
    is_default_fare_category smallint,
    eligibility_url          text,
    extras                   jsonb,
    PRIMARY KEY (feed_version_id, rider_category_id)
) PARTITION BY LIST (feed_version_id);

CREATE TABLE gtfs.fare_media (
    feed_version_id bigint NOT NULL,
    fare_media_id   text NOT NULL,
    fare_media_name text,
    fare_media_type smallint,
    extras          jsonb,
    PRIMARY KEY (feed_version_id, fare_media_id)
) PARTITION BY LIST (feed_version_id);

CREATE TABLE gtfs.fare_products (
    feed_version_id   bigint NOT NULL,
    fare_product_id   text,
    fare_product_name text,
    rider_category_id text,
    fare_media_id     text,
    amount            numeric,
    currency          text,
    extras            jsonb
) PARTITION BY LIST (feed_version_id);
CREATE UNIQUE INDEX fare_products_key ON gtfs.fare_products (feed_version_id, fare_product_id, rider_category_id, fare_media_id) NULLS NOT DISTINCT;

CREATE TABLE gtfs.fare_leg_rules (
    feed_version_id         bigint NOT NULL,
    leg_group_id            text,
    network_id              text,
    from_area_id            text,
    to_area_id              text,
    from_timeframe_group_id text,
    to_timeframe_group_id   text,
    fare_product_id         text,
    rule_priority           integer,
    extras                  jsonb
) PARTITION BY LIST (feed_version_id);
CREATE UNIQUE INDEX fare_leg_rules_key ON gtfs.fare_leg_rules (feed_version_id, network_id, from_area_id, to_area_id, from_timeframe_group_id, to_timeframe_group_id, fare_product_id) NULLS NOT DISTINCT;

CREATE TABLE gtfs.fare_leg_join_rules (
    feed_version_id bigint NOT NULL,
    from_network_id text,
    to_network_id   text,
    from_stop_id    text,
    to_stop_id      text,
    extras          jsonb
) PARTITION BY LIST (feed_version_id);
CREATE UNIQUE INDEX fare_leg_join_rules_key ON gtfs.fare_leg_join_rules (feed_version_id, from_network_id, to_network_id, from_stop_id, to_stop_id) NULLS NOT DISTINCT;

CREATE TABLE gtfs.fare_transfer_rules (
    feed_version_id     bigint NOT NULL,
    from_leg_group_id   text,
    to_leg_group_id     text,
    transfer_count      integer,
    duration_limit      integer,
    duration_limit_type smallint,
    fare_transfer_type  smallint,
    fare_product_id     text,
    extras              jsonb
) PARTITION BY LIST (feed_version_id);
CREATE UNIQUE INDEX fare_transfer_rules_key ON gtfs.fare_transfer_rules (feed_version_id, from_leg_group_id, to_leg_group_id, fare_product_id, transfer_count, duration_limit) NULLS NOT DISTINCT;

CREATE TABLE gtfs.areas (
    feed_version_id bigint NOT NULL,
    area_id         text NOT NULL,
    area_name       text,
    extras          jsonb,
    PRIMARY KEY (feed_version_id, area_id)
) PARTITION BY LIST (feed_version_id);

CREATE TABLE gtfs.stop_areas (
    feed_version_id bigint NOT NULL,
    area_id         text,
    stop_id         text,
    extras          jsonb
) PARTITION BY LIST (feed_version_id);

CREATE TABLE gtfs.networks (
    feed_version_id bigint NOT NULL,
    network_id      text NOT NULL,
    network_name    text,
    extras          jsonb,
    PRIMARY KEY (feed_version_id, network_id)
) PARTITION BY LIST (feed_version_id);

CREATE TABLE gtfs.route_networks (
    feed_version_id bigint NOT NULL,
    network_id      text,
    route_id        text NOT NULL,
    extras          jsonb,
    PRIMARY KEY (feed_version_id, route_id)
) PARTITION BY LIST (feed_version_id);


CREATE TABLE gtfs.shapes (
    feed_version_id     bigint NOT NULL,
    shape_id            text NOT NULL,
    shape_pt_lat        double precision,
    shape_pt_lon        double precision,
    shape_pt_sequence   integer NOT NULL,
    shape_dist_traveled double precision,
    extras              jsonb,
    PRIMARY KEY (feed_version_id, shape_id, shape_pt_sequence)
) PARTITION BY LIST (feed_version_id);

CREATE TABLE gtfs.shape_lines (
    feed_version_id bigint NOT NULL,
    shape_id        text NOT NULL,
    geom            geography(LineString, 4326) NOT NULL,
    PRIMARY KEY (feed_version_id, shape_id)
) PARTITION BY LIST (feed_version_id);
CREATE INDEX shape_lines_geom_gist ON gtfs.shape_lines USING gist (geom);

CREATE TABLE gtfs.frequencies (
    feed_version_id bigint NOT NULL,
    trip_id         text NOT NULL,
    start_time      integer NOT NULL,
    end_time        integer,
    headway_secs    integer,
    exact_times     smallint,
    extras          jsonb,
    PRIMARY KEY (feed_version_id, trip_id, start_time)
) PARTITION BY LIST (feed_version_id);


CREATE TABLE gtfs.transfers (
    feed_version_id   bigint NOT NULL,
    from_stop_id      text,
    to_stop_id        text,
    from_route_id     text,
    to_route_id       text,
    from_trip_id      text,
    to_trip_id        text,
    transfer_type     smallint,
    min_transfer_time integer,
    extras            jsonb
) PARTITION BY LIST (feed_version_id);
CREATE UNIQUE INDEX transfers_key ON gtfs.transfers (feed_version_id, from_stop_id, to_stop_id, from_trip_id, to_trip_id, from_route_id, to_route_id) NULLS NOT DISTINCT;

CREATE TABLE gtfs.pathways (
    feed_version_id        bigint NOT NULL,
    pathway_id             text NOT NULL,
    from_stop_id           text,
    to_stop_id             text,
    pathway_mode           smallint,
    is_bidirectional       smallint,
    length                 double precision,
    traversal_time         integer,
    stair_count            integer,
    max_slope              double precision,
    min_width              double precision,
    signposted_as          text,
    reversed_signposted_as text,
    extras                 jsonb,
    PRIMARY KEY (feed_version_id, pathway_id)
) PARTITION BY LIST (feed_version_id);

CREATE TABLE gtfs.levels (
    feed_version_id bigint NOT NULL,
    level_id        text NOT NULL,
    level_index     double precision,
    level_name      text,
    extras          jsonb,
    PRIMARY KEY (feed_version_id, level_id)
) PARTITION BY LIST (feed_version_id);


CREATE TABLE gtfs.location_groups (
    feed_version_id     bigint NOT NULL,
    location_group_id   text NOT NULL,
    location_group_name text,
    extras              jsonb,
    PRIMARY KEY (feed_version_id, location_group_id)
) PARTITION BY LIST (feed_version_id);

CREATE TABLE gtfs.location_group_stops (
    feed_version_id   bigint NOT NULL,
    location_group_id text,
    stop_id           text,
    extras            jsonb
) PARTITION BY LIST (feed_version_id);

CREATE TABLE gtfs.locations (
    feed_version_id bigint NOT NULL,
    id              text NOT NULL,
    stop_name       text,
    stop_desc       text,
    geom            geography(Geometry, 4326),
    extras          jsonb,
    PRIMARY KEY (feed_version_id, id)
) PARTITION BY LIST (feed_version_id);
CREATE INDEX locations_geom_gist ON gtfs.locations USING gist (geom);

CREATE TABLE gtfs.booking_rules (
    feed_version_id           bigint NOT NULL,
    booking_rule_id           text NOT NULL,
    booking_type              smallint,
    prior_notice_duration_min integer,
    prior_notice_duration_max integer,
    prior_notice_last_day     integer,
    prior_notice_last_time    integer,
    prior_notice_start_day    integer,
    prior_notice_start_time   integer,
    prior_notice_service_id   text,
    message                   text,
    pickup_message            text,
    drop_off_message          text,
    phone_number              text,
    info_url                  text,
    booking_url               text,
    extras                    jsonb,
    PRIMARY KEY (feed_version_id, booking_rule_id)
) PARTITION BY LIST (feed_version_id);


CREATE TABLE gtfs.translations (
    feed_version_id bigint NOT NULL,
    table_name      text,
    field_name      text,
    language        text,
    translation     text,
    record_id       text,
    record_sub_id   text,
    field_value     text,
    extras          jsonb
) PARTITION BY LIST (feed_version_id);
CREATE UNIQUE INDEX translations_key ON gtfs.translations (feed_version_id, table_name, field_name, language, record_id, record_sub_id, md5(field_value)) NULLS NOT DISTINCT;

CREATE TABLE gtfs.feed_info (
    feed_version_id     bigint NOT NULL,
    feed_publisher_name text,
    feed_publisher_url  text,
    feed_lang           text,
    default_lang        text,
    feed_start_date     date,
    feed_end_date       date,
    feed_version        text,
    feed_contact_email  text,
    feed_contact_url    text,
    extras              jsonb
) PARTITION BY LIST (feed_version_id);

CREATE TABLE gtfs.attributions (
    feed_version_id   bigint NOT NULL,
    attribution_id    text,
    agency_id         text,
    route_id          text,
    trip_id           text,
    organization_name text,
    is_producer       smallint,
    is_operator       smallint,
    is_authority      smallint,
    attribution_url   text,
    attribution_email text,
    attribution_phone text,
    extras            jsonb
) PARTITION BY LIST (feed_version_id);
CREATE UNIQUE INDEX attributions_key ON gtfs.attributions (feed_version_id, attribution_id) NULLS NOT DISTINCT;


CREATE FUNCTION gtfs.create_version_partitions(p_version bigint) RETURNS void
LANGUAGE plpgsql AS $$
DECLARE
    parent record;
BEGIN
    FOR parent IN
        SELECT c.relname
        FROM pg_partitioned_table pt
        JOIN pg_class c ON c.oid = pt.partrelid
        WHERE c.relnamespace = 'gtfs'::regnamespace
          AND NOT c.relispartition
        ORDER BY c.relname
    LOOP
        IF to_regclass(format('gtfs.%I', parent.relname || '_v' || p_version)) IS NULL THEN
            EXECUTE format(
                'CREATE TABLE gtfs.%I PARTITION OF gtfs.%I FOR VALUES IN (%s)',
                parent.relname || '_v' || p_version, parent.relname, p_version);
        END IF;
    END LOOP;
END;
$$;

CREATE FUNCTION gtfs.drop_version_partitions(p_version bigint) RETURNS void
LANGUAGE plpgsql AS $$
DECLARE
    parent record;
BEGIN
    FOR parent IN
        SELECT c.relname
        FROM pg_partitioned_table pt
        JOIN pg_class c ON c.oid = pt.partrelid
        WHERE c.relnamespace = 'gtfs'::regnamespace
          AND NOT c.relispartition
        ORDER BY c.relname
    LOOP
        IF to_regclass(format('gtfs.%I', parent.relname || '_v' || p_version)) IS NOT NULL THEN
            EXECUTE format('DROP TABLE gtfs.%I', parent.relname || '_v' || p_version);
        END IF;
    END LOOP;
END;
$$;
