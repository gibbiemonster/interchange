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

using HotChocolate.CostAnalysis.Types;
using Interchange.Application.Query;

namespace Interchange.Api.GraphQL;

internal static class LimitedListExtensions
{
    public static IObjectFieldDescriptor LimitedList(this IObjectFieldDescriptor field, int defaultLimit) =>
        field
            .Argument("limit", a => a.Type<NonNullType<IntType>>().DefaultValue(defaultLimit)
                .Description($"Specify the maximum number of results, clamped to [1, {QueryClamps.MaxLimit}]. Use a value of zero or more."))
            .Directive(new ListSizeDirective(QueryClamps.MaxLimit, ["limit"], null, false, defaultLimit));
}
