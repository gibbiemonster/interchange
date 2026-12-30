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

using Interchange.Domain.Schedule.Routes;

namespace Interchange.Api.GraphQL;

internal sealed class BadgeShapeType() : MappedEnumType<BadgeShape>("BadgeShape",
    "Get the outline of a route badge on signs.",
    (BadgeShape.Circle, "CIRCLE", "Use a circle."),
    (BadgeShape.RoundedRect, "ROUNDED_RECT", "Use a rectangle with rounded corners."),
    (BadgeShape.Diamond, "DIAMOND", "Use a diamond, often for an express variant."),
    (BadgeShape.Rect, "RECT", "Use a rectangle with square corners."),
    (BadgeShape.None, "NONE", "Use no outline; show the text alone."));
