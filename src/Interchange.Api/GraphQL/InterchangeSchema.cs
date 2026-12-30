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

using HotChocolate.Execution.Configuration;
using Interchange.Application.Query;

namespace Interchange.Api.GraphQL;

internal static class InterchangeSchema
{
    public const int MaxDepth = 12;

    public const int MaxCost = 25_000;

    public static IRequestExecutorBuilder AddInterchangeGraphQL(this IServiceCollection services) =>
        services
            .AddGraphQLServer()
            .AddGlobalObjectIdentification(o => o.MaxAllowedNodeBatchSize = NodeFieldsTypeInterceptor.MaxNodes)
            .TryAddTypeInterceptor<NodeFieldsTypeInterceptor>()
            .AddErrorFilter<ApiErrorFilter>()
            .ConfigureSchemaServices(s => s.AddSingleton<INodeIdSerializer, InterchangeNodeIdSerializer>())
            .AddType(new DateTimeType("DateTime", "Show each value as ISO-8601 with offset, in the local offset of its feed, or in UTC when the feed has no usable time zone.",
                BindingBehavior.Implicit, new DateTimeOptions()))
            .AddType(new DateType("Date", "Show the calendar date as yyyy-MM-dd.", BindingBehavior.Implicit, disableFormatCheck: false))
            .AddType(new DurationType("Duration", "Show the duration as ISO-8601, e.g. PT1H or PT30M.", DurationFormat.Iso8601, BindingBehavior.Implicit))
            .AddQueryType<QueryType>()
            .AddType<OrgType>()
            .AddType<FeedType>()
            .AddType<FeedVersionType>()
            .AddType<StopType>()
            .AddType<StopDistanceType>()
            .AddType<RouteType>()
            .AddType<BadgeType>()
            .AddType<TransitMapType>()
            .AddType<MapLineType>()
            .AddType<MapStationType>()
            .AddType<TripPlanType>()
            .AddType<TripOptionType>()
            .AddType<TripLegType>()
            .AddType<TripEndInputType>()
            .AddType<ScheduledTripType>()
            .AddType<TripType>()
            .AddType<StopTimeEstimateType>()
            .AddType<StopVisitType>()
            .AddType<CarriageType>()
            .AddType<VehicleType>()
            .AddType<VehicleDistanceType>()
            .AddType<TimeRangeType>()
            .AddType<TranslationType>()
            .AddType<InformedEntityType>()
            .AddType<AlertType>()
            .AddType<RealtimeStatusType>()
            .AddType<LocationTypeType>()
            .AddType<ModeType>()
            .AddType<BadgeShapeType>()
            .AddType<BoardingRuleType>()
            .AddType<TripScheduleRelationshipType>()
            .AddType<TimeSourceType>()
            .AddType<StopTimeStatusType>()
            .AddType<VehicleStopStatusType>()
            .AddType<OccupancyStatusType>()
            .AddType<CongestionLevelType>()
            .AddType<AlertCauseType>()
            .AddType<AlertEffectType>()
            .AddType<AlertSeverityType>()
            .AddDataLoader<StopByRefDataLoader>()
            .AddDataLoader<RouteByRefDataLoader>()
            .AddDataLoader<StopByVersionDataLoader>()
            .AddDataLoader<RouteByVersionDataLoader>()
            .AddDataLoader<ScheduledTripByVersionDataLoader>()
            .AddDataLoader<RetainedScheduledTripDataLoader>()
            .AddDataLoader<ChildStopsDataLoader>()
            .AddDataLoader<RoutesAtStopDataLoader>()
            .AddDataLoader<StopVisitsDataLoader>()
            .AddDataLoader<VehicleDataLoader>()
            .AddDataLoader<FeedStatusDataLoader>()
            .AddDataLoader<AlertsDataLoader>()
            .AddDataLoader<OrgDataLoader>()
            .AddDataLoader<TripInstanceDataLoader>()
            .ModifyCostOptions(o =>
            {
                o.MaxFieldCost = MaxCost;
                o.MaxTypeCost = MaxCost;
                o.EnforceCostLimits = true;
                o.DefaultListSize = QueryClamps.MaxLimit;
            })
            .AddMaxExecutionDepthRule(MaxDepth, skipIntrospectionFields: true)
            .SkipCostAnalysisForIntrospection()
            .DisableIntrospection(false)
            .ModifyRequestOptions(o => o.IncludeExceptionDetails = false);
}
