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

using System.Text.Json;
using System.Text.Json.Serialization;
using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;

namespace Interchange.Infrastructure.Realtime.Redis;

internal static class RealtimeJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper) },
    };
}

internal sealed record EstimateDoc(long? Scheduled, long? Estimated, int? DelaySeconds, TimeSource Source, StopTimeStatus Status);

internal sealed record ResolvedStopDoc(
    int? StopSequence,
    string StopId,
    EstimateDoc Arrival,
    EstimateDoc Departure,
    int PickupType,
    int DropOffType,
    string? AssignedStopId,
    IReadOnlyDictionary<string, string>? Extensions);

internal sealed record ResolvedTripDoc(
    string Key,
    string TripId,
    string ServiceDate,
    int? StartTime,
    string? RouteId,
    int? DirectionId,
    long? VersionId,
    RtTripScheduleRelationship Relationship,
    string? VehicleKey,
    string? VehicleLabel,
    long? Timestamp,
    long SourceId,
    IReadOnlyList<ResolvedStopDoc> Stops,
    IReadOnlyDictionary<string, string>? Extensions);

internal sealed record TripDescriptorDoc(
    string? TripId,
    string? RouteId,
    int? DirectionId,
    int? StartTime,
    string? StartDate,
    RtTripScheduleRelationship ScheduleRelationship);

internal sealed record CarriageDoc(string? Id, string? Label, RtOccupancyStatus? OccupancyStatus, int? OccupancyPercentage, int Sequence);

internal sealed record VehicleDoc(
    string Key,
    string EntityId,
    string? VehicleId,
    string? Label,
    string? LicensePlate,
    TripDescriptorDoc? Trip,
    string? TripKey,
    double? Lat,
    double? Lon,
    float? Bearing,
    float? Speed,
    double? Odometer,
    int? CurrentStopSequence,
    string? StopId,
    RtVehicleStopStatus? CurrentStatus,
    long? Timestamp,
    RtCongestionLevel? CongestionLevel,
    RtOccupancyStatus? OccupancyStatus,
    int? OccupancyPercentage,
    IReadOnlyList<CarriageDoc> Carriages,
    long SourceId,
    IReadOnlyDictionary<string, string>? Extensions);

internal sealed record TranslationDoc(string Text, string? Language);

internal sealed record TimeRangeDoc(long? Start, long? End);

internal sealed record InformedEntityDoc(
    string? AgencyId,
    string? RouteId,
    int? RouteType,
    int? DirectionId,
    TripDescriptorDoc? Trip,
    string? StopId);

internal sealed record AlertDoc(
    string Id,
    IReadOnlyList<TimeRangeDoc> ActivePeriods,
    IReadOnlyList<InformedEntityDoc> InformedEntities,
    RtAlertCause Cause,
    RtAlertEffect Effect,
    RtAlertSeverity Severity,
    IReadOnlyList<TranslationDoc>? Url,
    IReadOnlyList<TranslationDoc>? HeaderText,
    IReadOnlyList<TranslationDoc>? DescriptionText,
    IReadOnlyDictionary<string, string>? Extensions);

internal sealed record SourceHealthDoc(
    long SourceId,
    RealtimeFeedKinds Kinds,
    int PollIntervalSeconds,
    long LastAttemptAt,
    long? LastSuccessAt,
    long? HeaderTimestamp,
    int EntityCount,
    string? Error);

internal sealed record MatchStatsDoc(
    int Matched,
    int Added,
    int Unmatched,
    IReadOnlyDictionary<string, int> UnmatchedByReason,
    IReadOnlyList<string> UnmatchedSamples);

internal sealed record RealtimeMetaDoc(
    long Generation,
    long PolledAt,
    IReadOnlyList<SourceHealthDoc> Sources,
    IReadOnlyList<long> Versions,
    MatchStatsDoc Matching);
