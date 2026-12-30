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

internal sealed class StopTimeEstimateType : ObjectType<EstimateModel>
{
    protected override void Configure(IObjectTypeDescriptor<EstimateModel> d)
    {
        d.Name("StopTimeEstimate");
        d.Description("Read the scheduled and expected time of an arrival or departure.");
        d.BindFieldsExplicitly();
        d.Field(m => m.Scheduled).Description("Get the time in the published schedule. Null for runs that are not in the schedule.").Type<DateTimeType>();
        d.Field(m => m.Estimated)
            .Description("Get the best available time: the realtime prediction, or else the scheduled time. Null when the stop is canceled or skipped.")
            .Type<DateTimeType>();
        d.Field(m => m.DelaySeconds).Description("Get the seconds late compared with the schedule. Negative when early. Null when not known.").Type<IntType>();
        d.Field(m => m.Source).Description("Get where the estimated time comes from.").Type<NonNullType<TimeSourceType>>();
        d.Field(m => m.Status).Description("Get whether the run serves this stop.").Type<NonNullType<StopTimeStatusType>>();
        d.Field(m => m.RealtimeAgeSeconds).Description("Get the age of the realtime data behind this estimate, in seconds. Null when the estimate is from the schedule.")
            .Type<IntType>();
    }
}
