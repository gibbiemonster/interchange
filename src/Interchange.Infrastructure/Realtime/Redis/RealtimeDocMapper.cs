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

using System.Globalization;
using System.Text.Json;
using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Timetable;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Realtime.Redis;

internal static class RealtimeDocMapper
{
    private const string DateFormat = "yyyy-MM-dd";


    public static string Serialize<T>(T doc) => JsonSerializer.Serialize(doc, RealtimeJson.Options);

    public static T Deserialize<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, RealtimeJson.Options) ?? throw new JsonException($"Check that the {typeof(T).Name} document is not null.");


    public static ResolvedTripDoc ToDoc(ResolvedTrip trip) => new(
        trip.Key.ToString(),
        trip.Key.TripId,
        trip.Key.ServiceDate.ToString(DateFormat, CultureInfo.InvariantCulture),
        trip.Key.StartTime?.TotalSeconds,
        trip.RouteId,
        trip.DirectionId,
        trip.VersionId?.Value,
        trip.Relationship,
        trip.VehicleKey,
        trip.VehicleLabel,
        Epoch(trip.Timestamp),
        trip.SourceId.Value,
        [.. trip.Stops.Select(ToDoc)],
        StoredBag(trip.Extensions));

    public static ResolvedTrip FromDoc(ResolvedTripDoc doc) => new(
        TripInstanceKey.Parse(doc.Key),
        doc.RouteId,
        doc.DirectionId,
        doc.VersionId is { } v ? new FeedVersionId(v) : null,
        doc.Relationship,
        doc.VehicleKey,
        doc.VehicleLabel,
        Instant(doc.Timestamp),
        new RealtimeSourceId(doc.SourceId),
        [.. doc.Stops.Select(FromDoc)],
        DomainBag(doc.Extensions));

    private static ResolvedStopDoc ToDoc(ResolvedStopTime stop) => new(
        stop.StopSequence, stop.StopId, ToDoc(stop.Arrival), ToDoc(stop.Departure),
        GtfsCodes.BoardingCode(stop.PickupType), GtfsCodes.BoardingCode(stop.DropOffType),
        stop.AssignedStopId, StoredBag(stop.Extensions));

    private static ResolvedStopTime FromDoc(ResolvedStopDoc doc) => new(
        doc.StopSequence, doc.StopId, FromDoc(doc.Arrival), FromDoc(doc.Departure),
        GtfsCodes.Boarding(doc.PickupType), GtfsCodes.Boarding(doc.DropOffType),
        doc.AssignedStopId, DomainBag(doc.Extensions));

    private static EstimateDoc ToDoc(StopTimeEstimate e) =>
        new(Epoch(e.Scheduled), Epoch(e.Estimated), e.DelaySeconds, e.Source, e.Status);

    private static StopTimeEstimate FromDoc(EstimateDoc doc) =>
        new(Instant(doc.Scheduled), Instant(doc.Estimated), doc.DelaySeconds, doc.Source, doc.Status);


    public static VehicleDoc ToDoc(ResolvedVehicle resolved)
    {
        var v = resolved.Vehicle;
        return new VehicleDoc(
            resolved.Key,
            v.EntityId,
            v.Vehicle?.Id,
            v.Vehicle?.Label,
            v.Vehicle?.LicensePlate,
            v.Trip is { } trip ? ToDoc(trip) : null,
            resolved.Trip?.ToString(),
            v.Position?.Latitude,
            v.Position?.Longitude,
            v.Position?.Bearing,
            v.Position?.Speed,
            v.Position?.Odometer,
            v.CurrentStopSequence,
            v.StopId,
            v.CurrentStatus,
            Epoch(v.Timestamp),
            v.CongestionLevel,
            v.OccupancyStatus,
            v.OccupancyPercentage,
            [.. v.Carriages.Select(c => new CarriageDoc(c.Id, c.Label, c.OccupancyStatus, c.OccupancyPercentage, c.Sequence))],
            resolved.SourceId.Value,
            StoredBag(v.Extensions));
    }

    public static ResolvedVehicle FromDoc(VehicleDoc doc)
    {
        var descriptor = doc.VehicleId is null && doc.Label is null && doc.LicensePlate is null
            ? null
            : new RtVehicleDescriptor(doc.VehicleId, doc.Label, doc.LicensePlate);
        var position = doc is { Lat: { } lat, Lon: { } lon } ? new RtPosition(lat, lon, doc.Bearing, doc.Speed, doc.Odometer) : null;
        var vehicle = new RtVehicle(
            doc.EntityId,
            doc.Trip is { } trip ? FromDoc(trip) : null,
            descriptor,
            position,
            doc.CurrentStopSequence,
            doc.StopId,
            doc.CurrentStatus,
            Instant(doc.Timestamp),
            doc.CongestionLevel,
            doc.OccupancyStatus,
            doc.OccupancyPercentage,
            [.. doc.Carriages.Select(c => new RtCarriage(c.Id, c.Label, c.OccupancyStatus, c.OccupancyPercentage, c.Sequence))],
            DomainBag(doc.Extensions));
        return new ResolvedVehicle(vehicle, doc.TripKey is { } key ? TripInstanceKey.Parse(key) : null, new RealtimeSourceId(doc.SourceId));
    }

    private static TripDescriptorDoc ToDoc(RtTripDescriptor d) => new(
        d.TripId,
        d.RouteId,
        d.DirectionId,
        d.StartTime?.TotalSeconds,
        d.StartDate?.ToString(DateFormat, CultureInfo.InvariantCulture),
        d.ScheduleRelationship);

    private static RtTripDescriptor FromDoc(TripDescriptorDoc doc) => new(
        doc.TripId,
        doc.RouteId,
        doc.DirectionId,
        doc.StartTime is { } seconds ? ServiceTime.FromSeconds(seconds) : null,
        doc.StartDate is { } date ? DateOnly.ParseExact(date, DateFormat, CultureInfo.InvariantCulture) : null,
        doc.ScheduleRelationship);


    public static AlertDoc ToDoc(RtAlert alert) => new(
        alert.Id,
        [.. alert.ActivePeriods.Select(p => new TimeRangeDoc(Epoch(p.Start), Epoch(p.End)))],
        [.. alert.InformedEntities.Select(e => new InformedEntityDoc(
            e.AgencyId, e.RouteId, e.RouteType, e.DirectionId, e.Trip is { } trip ? ToDoc(trip) : null, e.StopId))],
        alert.Cause,
        alert.Effect,
        alert.Severity,
        ToDoc(alert.Url),
        ToDoc(alert.HeaderText),
        ToDoc(alert.DescriptionText),
        StoredBag(alert.Extensions));

    public static RtAlert FromDoc(AlertDoc doc) => new(
        doc.Id,
        [.. doc.ActivePeriods.Select(p => new RtTimeRange(Instant(p.Start), Instant(p.End)))],
        [.. doc.InformedEntities.Select(e => new RtInformedEntity(
            e.AgencyId, e.RouteId, e.RouteType, e.DirectionId, e.Trip is { } trip ? FromDoc(trip) : null, e.StopId))],
        doc.Cause,
        doc.Effect,
        doc.Severity,
        FromDoc(doc.Url),
        FromDoc(doc.HeaderText),
        FromDoc(doc.DescriptionText),
        DomainBag(doc.Extensions));

    private static IReadOnlyList<TranslationDoc>? ToDoc(RtTranslatedString? value) =>
        value is null ? null : [.. value.Translations.Select(t => new TranslationDoc(t.Text, t.Language))];

    private static RtTranslatedString? FromDoc(IReadOnlyList<TranslationDoc>? value) =>
        value is null ? null : new RtTranslatedString([.. value.Select(t => new RtTranslation(t.Text, t.Language))]);


    public static RealtimeMetaDoc ToDoc(RealtimeMeta meta, long generation) => new(
        generation,
        Epoch(meta.PolledAt),
        [.. meta.Sources.Select(s => new SourceHealthDoc(
            s.SourceId.Value,
            s.Kinds,
            checked((int)s.PollInterval.TotalSeconds),
            Epoch(s.LastAttemptAt),
            Epoch(s.LastSuccessAt),
            Epoch(s.HeaderTimestamp),
            s.EntityCount,
            s.Error))],
        [.. meta.Versions.Select(v => v.Value)],
        new MatchStatsDoc(
            meta.Matching.Matched,
            meta.Matching.Added,
            meta.Matching.Unmatched,
            meta.Matching.UnmatchedByReason,
            meta.Matching.UnmatchedSamples));

    public static RealtimeMeta FromDoc(RealtimeMetaDoc doc) => new(
        DateTimeOffset.FromUnixTimeSeconds(doc.PolledAt),
        [.. doc.Sources.Select(s => new SourceHealth(
            new RealtimeSourceId(s.SourceId),
            s.Kinds,
            TimeSpan.FromSeconds(s.PollIntervalSeconds),
            DateTimeOffset.FromUnixTimeSeconds(s.LastAttemptAt),
            Instant(s.LastSuccessAt),
            Instant(s.HeaderTimestamp),
            s.EntityCount,
            s.Error))],
        [.. doc.Versions.Select(v => new FeedVersionId(v))],
        new MatchStats(
            doc.Matching.Matched,
            doc.Matching.Added,
            doc.Matching.Unmatched,
            new Dictionary<string, int>(doc.Matching.UnmatchedByReason, StringComparer.Ordinal),
            [.. doc.Matching.UnmatchedSamples]));


    private static long Epoch(DateTimeOffset value) => value.ToUnixTimeSeconds();

    private static long? Epoch(DateTimeOffset? value) => value?.ToUnixTimeSeconds();

    private static DateTimeOffset? Instant(long? epochSeconds) =>
        epochSeconds is { } s ? DateTimeOffset.FromUnixTimeSeconds(s) : null;

    private static IReadOnlyDictionary<string, string>? StoredBag(IReadOnlyDictionary<string, string> extensions) =>
        extensions.Count == 0 ? null : extensions;

    private static IReadOnlyDictionary<string, string> DomainBag(IReadOnlyDictionary<string, string>? extensions) =>
        extensions is null || extensions.Count == 0
            ? RtExtensions.None
            : new Dictionary<string, string>(extensions, StringComparer.Ordinal);
}
