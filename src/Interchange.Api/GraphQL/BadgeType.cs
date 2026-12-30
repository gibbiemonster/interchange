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

internal sealed class BadgeType : ObjectType<Badge>
{
    protected override void Configure(IObjectTypeDescriptor<Badge> d)
    {
        d.Name("Badge");
        d.Description("Show how a route is drawn on signs and maps.");
        d.BindFieldsExplicitly();
        d.Field(m => m.Text).Description("Get the text printed on the sign, e.g. \"RD\", \"A\" or \"D20\". Expect 1 to 3 characters in most cases.")
            .Type<NonNullType<StringType>>();
        d.Field(m => m.Shape).Description("Get the outline of the badge.").Type<NonNullType<BadgeShapeType>>();
        d.Field(m => m.Color).Description("Get the fill of the badge shape, the route color, as six hex digits without '#'.").Type<NonNullType<StringType>>();
        d.Field(m => m.TextColor).Description("Get the text color as six hex digits without '#', computed from contrast when the feed has none.")
            .Type<NonNullType<StringType>>();
        d.Field(m => m.BackgroundColor)
            .Description("Get the surface the badge sits on: the provider's sign color (e.g. NYCT black), or else a dark muted shade of color.")
            .Type<NonNullType<StringType>>();
    }
}
