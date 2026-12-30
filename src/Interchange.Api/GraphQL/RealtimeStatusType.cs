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

internal sealed class RealtimeStatusType() : MappedEnumType<RealtimeStatus>("RealtimeStatus",
    "Read the health of a feed's realtime data.",
    (RealtimeStatus.Ok, "OK", "Use when all realtime data is current."),
    (RealtimeStatus.Stale, "STALE", "Use when some realtime data is old or missing. Affected times fall back to the schedule."),
    (RealtimeStatus.Down, "DOWN", "Use when no realtime data has arrived recently. Times fall back to the schedule."),
    (RealtimeStatus.None, "NONE", "Use when the feed has no realtime data."));
