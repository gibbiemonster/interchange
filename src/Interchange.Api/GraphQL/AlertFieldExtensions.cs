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

internal static class AlertFieldExtensions
{
    public static IObjectFieldDescriptor Language(this IObjectFieldDescriptor field) =>
        field.Argument("language", a => a.Type<StringType>()
                .Description("Specify the language as a BCP-47 tag, e.g. \"en\" or \"es\". Without a match, fall back to the same base language, then the untagged text, then the first translation."))
            .Type<StringType>();
}
