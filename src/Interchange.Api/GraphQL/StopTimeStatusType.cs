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

internal sealed class StopTimeStatusType() : MappedEnumType<StopTimeStatus>("StopTimeStatus",
    "Read whether a run serves a stop.",
    (StopTimeStatus.Scheduled, "SCHEDULED", "Use when the run serves the stop."),
    (StopTimeStatus.Canceled, "CANCELED", "Use when the whole run is canceled."),
    (StopTimeStatus.Skipped, "SKIPPED", "Use when the run passes this stop without serving it."),
    (StopTimeStatus.Added, "ADDED", "Use when the stop belongs to a run that is not in the schedule."));
