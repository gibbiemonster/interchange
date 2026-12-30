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

using Interchange.Application.Query;

namespace Interchange.Api.GraphQL;

internal static class VisitArgumentExtensions
{
    public static IObjectFieldDescriptor VisitArguments(this IObjectFieldDescriptor field) =>
        field
            .Argument("from", a => a.Type<DateTimeType>()
                .Description("Specify the start of the window. Defaults to now. Omit it when `after` is given."))
            .Argument("window", a => a.Type<NonNullType<DurationType>>().DefaultValue(QueryClamps.DefaultWindow)
                .Description("Specify the length of the window, clamped to at most PT6H. Zero means the default PT1H. Do not use a negative value."))
            .Argument("after", a => a.Type<StringType>()
                .Description("Specify the cursor from `StopVisit.cursor` of a previous page. Returns only visits after that one. The window then starts at that visit's time. "
                    + "Positions use current estimates, so a visit whose estimate changes between requests can move across the cursor."));
}
