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

internal sealed class VehicleDistanceType : ObjectType<VehicleDistanceModel>
{
    protected override void Configure(IObjectTypeDescriptor<VehicleDistanceModel> d)
    {
        d.Name("VehicleDistance");
        d.Description("Read a vehicle and its distance from the searched point.");
        d.BindFieldsExplicitly();
        d.Field(m => m.Vehicle).Description("Get the vehicle.").Type<NonNullType<VehicleType>>();
        d.Field(m => m.DistanceMeters).Description("Get the straight-line distance from the searched point, in metres.").Type<NonNullType<FloatType>>();
    }
}
