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

internal sealed class CarriageType : ObjectType<CarriageModel>
{
    protected override void Configure(IObjectTypeDescriptor<CarriageModel> d)
    {
        d.Name("Carriage");
        d.Description("Get one car of a multi-car vehicle, as reported by realtime data.");
        d.BindFieldsExplicitly();
        d.Field(m => m.Id).Description("Get the feed's identifier for the car, or null if the feed has none.").Type<StringType>();
        d.Field(m => m.Label).Description("Get the number or name shown on the car, or null if the feed has none.").Type<StringType>();
        d.Field(m => m.OccupancyStatus).Description("Get how full the car is, or null if not reported.").Type<OccupancyStatusType>();
        d.Field(m => m.OccupancyPercentage).Description("Get how full the car is as a percentage of its capacity, or null if not reported. Values can exceed 100.")
            .Type<IntType>();
        d.Field(m => m.Sequence).Description("Get the position of the car in the vehicle, counting from 1 at the front.").Type<NonNullType<IntType>>();
    }
}
