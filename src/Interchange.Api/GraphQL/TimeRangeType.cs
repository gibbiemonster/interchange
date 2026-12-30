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

internal sealed class TimeRangeType : ObjectType<TimeRangeModel>
{
    protected override void Configure(IObjectTypeDescriptor<TimeRangeModel> d)
    {
        d.Name("TimeRange");
        d.Description("Read a period of time. Either end can be open.");
        d.BindFieldsExplicitly();
        d.Field(m => m.Start).Description("Get the start of the period. Null when it has no start.").Type<DateTimeType>();
        d.Field(m => m.End).Description("Get the end of the period. Null when it has no end.").Type<DateTimeType>();
    }
}
