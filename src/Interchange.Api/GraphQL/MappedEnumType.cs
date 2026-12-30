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

internal abstract class MappedEnumType<T>(string name, string description, params (T Value, string Name, string Description)[] values) : EnumType<T>
    where T : struct, Enum
{
    public const string Evolution = "Expect new values. Treat unknown values as the closest UNKNOWN/OTHER value.";

    protected override void Configure(IEnumTypeDescriptor<T> descriptor)
    {
        descriptor.Name(name);
        descriptor.Description(description + " " + Evolution);
        descriptor.BindValuesExplicitly();
        foreach (var (value, valueName, valueDescription) in values) descriptor.Value(value).Name(valueName).Description(valueDescription);
    }
}
