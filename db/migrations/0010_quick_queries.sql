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

-- Compiling a query pays off for long reports. Here it took 4 s of a 4.2 s stop search: with a partition per feed
-- version, plans are large and look expensive, however few rows they touch.
DO $$
BEGIN
    EXECUTE format('ALTER DATABASE %I SET jit = off', current_database());
END;
$$;

-- The planner assumed 1000 matches in each of twenty feeds.
ALTER FUNCTION gtfs.stops_named_like(bigint, text) ROWS 20;
