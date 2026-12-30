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

using Interchange.Domain.Realtime;

namespace Interchange.Api.GraphQL;

internal sealed class TripScheduleRelationshipType() : MappedEnumType<RtTripScheduleRelationship>("TripScheduleRelationship",
    "Read how a run relates to the published schedule, as reported by realtime data, per GTFS Realtime.",
    (RtTripScheduleRelationship.Scheduled, "SCHEDULED", "Use when the run runs as scheduled, or there is no usable realtime data for it."),
    (RtTripScheduleRelationship.Added, "ADDED", "Use for an extra run that is not in the schedule."),
    (RtTripScheduleRelationship.Unscheduled, "UNSCHEDULED", "Use for a run with no fixed schedule, such as frequency-based service."),
    (RtTripScheduleRelationship.Canceled, "CANCELED", "Use when the scheduled run will not operate."),
    (RtTripScheduleRelationship.Replacement, "REPLACEMENT", "Use for a run that replaces the scheduled run with different times (deprecated in GTFS Realtime)."),
    (RtTripScheduleRelationship.Duplicated, "DUPLICATED", "Use for a copy of a scheduled run that starts at a different time."),
    (RtTripScheduleRelationship.Deleted, "DELETED", "Use when the run is removed. Do not show it to riders."),
    (RtTripScheduleRelationship.New, "NEW", "Use for a new run that is not in the schedule (experimental in GTFS Realtime)."));
