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

namespace Interchange.Api.GraphQL;

internal static class NearArgumentExtensions
{
    public static IObjectFieldDescriptor NearArguments(this IObjectFieldDescriptor field, int defaultRadius) =>
        field
            .Argument("lat", a => a.Type<NonNullType<FloatType>>().Description("Specify the latitude in decimal degrees (WGS 84), between -90 and 90."))
            .Argument("lon", a => a.Type<NonNullType<FloatType>>().Description("Specify the longitude in decimal degrees (WGS 84), between -180 and 180."))
            .Argument("radius", a => a.Type<NonNullType<IntType>>().DefaultValue(defaultRadius)
                .Description("Specify the search radius in metres, clamped to [1, 2000]. Do not use a negative value."));
}
