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

using Interchange.Domain.Schedule;

namespace Interchange.Api.GraphQL;

internal sealed class BoardingRuleType() : MappedEnumType<BoardingRule>("BoardingRule",
    "Get whether and how riders can board or leave at a stop.",
    (BoardingRule.Regular, "REGULAR", "Use when riders can board or leave as usual."),
    (BoardingRule.None, "NONE", "Use when riders cannot board or leave here."),
    (BoardingRule.PhoneAgency, "PHONE_AGENCY", "Use when riders must phone the agency to arrange it."),
    (BoardingRule.CoordinateWithDriver, "COORDINATE_WITH_DRIVER", "Use when riders must arrange it with the driver."));
