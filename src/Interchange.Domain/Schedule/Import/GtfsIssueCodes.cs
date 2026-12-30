// Copyright 2026 gibbiemonster
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

namespace Interchange.Domain.Schedule.Import;

public static class GtfsIssueCodes
{
    public const string MissingRequiredValue = "missing_required_value";
    public const string InvalidInteger = "invalid_integer";
    public const string InvalidFloat = "invalid_float";
    public const string InvalidDecimal = "invalid_decimal";
    public const string InvalidDate = "invalid_date";
    public const string InvalidTime = "invalid_time";
    public const string InvalidColor = "invalid_color";
    public const string InvalidEnum = "invalid_enum";
    public const string OutOfRange = "out_of_range";

    public const string WhitespaceTrimmed = "whitespace_trimmed";
    public const string ColorNormalized = "color_normalized";
    public const string DateFormatCoerced = "date_format_coerced";
    public const string IntegerFromDecimal = "integer_from_decimal";
    public const string EnumValueOutOfSpec = "enum_value_out_of_spec";

    public const string RowSkipped = "row_skipped";
    public const string DuplicateKey = "duplicate_key";
    public const string UnknownColumn = "unknown_column";
    public const string MissingRequiredColumn = "missing_required_column";
    public const string MissingRequiredFile = "missing_required_file";
    public const string UnknownFile = "unknown_file";
    public const string MalformedRow = "malformed_row";

    public const string ForeignKeyViolation = "foreign_key_violation";

    public const string AgencyTimezoneConflict = "agency_timezone_conflict";
    public const string AgencyTimezoneMissing = "agency_timezone_missing";
    public const string MultipleFeedInfoRows = "multiple_feed_info_rows";

    public const string GateRequiredTableEmpty = "gate_required_table_empty";
    public const string GateNoServiceCalendar = "gate_no_service_calendar";
    public const string GateShortTrips = "gate_short_trips";
    public const string GateRowCountDelta = "gate_row_count_delta";
    public const string GateSkipRatio = "gate_skip_ratio";
    public const string GateTableLossRatio = "gate_table_loss_ratio";
}
