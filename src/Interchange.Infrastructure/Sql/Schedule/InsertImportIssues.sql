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

INSERT INTO transit.feed_version_issues (
    feed_version_id, file, row_number, column_name, severity, code, message, occurrences)
SELECT @version, i.file, i.row_number, i.column_name, i.severity, i.code, i.message, i.occurrences
FROM unnest(
    @files::text[], @rowNumbers::bigint[], @columns::text[], @severities::text[],
    @codes::text[], @messages::text[], @occurrences::integer[])
    AS i(file, row_number, column_name, severity, code, message, occurrences);
