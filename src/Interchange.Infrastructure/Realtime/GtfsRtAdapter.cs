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
using Google.Protobuf;
using Interchange.Application.Realtime;
using Interchange.Domain.Quirks;
using Interchange.Domain.Realtime;
using Interchange.Domain.Schedule.Timetable;
using Proto = TransitRealtime;

namespace Interchange.Infrastructure.Realtime;

internal sealed class GtfsRtAdapter : IRealtimeAdapter
{
    public const int MaxWarnings = 50;

    private const ulong MaxUnixSeconds = 253402300799;

    public string Name => FeedQuirks.DefaultDecoder;

    public RtFeedSnapshot Decode(ReadOnlyMemory<byte> body)
    {
        Proto.FeedMessage message;
        try
        {
            message = Proto.FeedMessage.Parser.ParseFrom(body.Span);
        }
        catch (InvalidProtocolBufferException ex)
        {
            throw new RealtimeDecodeException($"Check that the body is a GTFS-RT FeedMessage: {ex.Message}", ex);
        }

        var header = message.Header ?? throw new RealtimeDecodeException("Check that the body is a GTFS-RT FeedMessage; the required header is missing.");
        if (!header.HasGtfsRealtimeVersion || string.IsNullOrWhiteSpace(header.GtfsRealtimeVersion))
            throw new RealtimeDecodeException("Check that the body is a GTFS-RT FeedMessage; header.gtfs_realtime_version is missing.");

        var incrementality = header.HasIncrementality
            ? header.Incrementality switch
            {
                Proto.FeedHeader.Types.Incrementality.FullDataset => RtIncrementality.FullDataset,
                Proto.FeedHeader.Types.Incrementality.Differential => RtIncrementality.Differential,
                _ => throw new RealtimeDecodeException($"Check header.incrementality; {header.Incrementality} is unknown."),
            }
            : RtIncrementality.FullDataset;
        if (incrementality == RtIncrementality.Differential)
            throw new RealtimeDecodeException("Send FULL_DATASET GTFS-RT messages; DIFFERENTIAL is not supported.");

        var decoder = new Decoder();
        var headerTimestamp = header.HasTimestamp ? decoder.Instant(header.Timestamp, "header.timestamp") : null;

        var tripUpdates = new List<RtTripUpdate>();
        var vehicles = new List<RtVehicle>();
        var alerts = new List<RtAlert>();
        foreach (var entity in message.Entity)
        {
            var id = entity.HasId ? entity.Id : "";
            if (entity.HasIsDeleted && entity.IsDeleted) continue;

            var any = false;
            if (entity.TripUpdate is { } tu)
            {
                any = true;
                if (decoder.TripUpdate(id, tu) is { } update) tripUpdates.Add(update);
            }
            if (entity.Vehicle is { } vp)
            {
                any = true;
                vehicles.Add(decoder.Vehicle(id, vp));
            }
            if (entity.Alert is { } alert)
            {
                any = true;
                alerts.Add(decoder.Alert(id, alert));
            }
            if (!any) decoder.Warn($"Add a trip_update, vehicle or alert to entity '{id}'");
        }

        return new RtFeedSnapshot(
            headerTimestamp, incrementality, header.GtfsRealtimeVersion, tripUpdates, vehicles, alerts, decoder.Warnings);
    }

    private sealed class Decoder
    {
        private readonly List<string> _warnings = [];

        public IReadOnlyList<string> Warnings => _warnings;

        public void Warn(string warning)
        {
            if (_warnings.Count < MaxWarnings) _warnings.Add(warning);
        }

        public DateTimeOffset? Instant(ulong unixSeconds, string what)
        {
            if (unixSeconds == 0) return null;
            if (unixSeconds > MaxUnixSeconds)
            {
                Warn($"Check {what}; {unixSeconds} is out of range");
                return null;
            }
            return DateTimeOffset.FromUnixTimeSeconds((long)unixSeconds);
        }

        private DateTimeOffset? Instant(long unixSeconds, string what) =>
            unixSeconds < 0 ? WarnNull($"Check {what}; {unixSeconds} is negative") : Instant((ulong)unixSeconds, what);

        private DateTimeOffset? WarnNull(string warning)
        {
            Warn(warning);
            return null;
        }

        public RtTripUpdate? TripUpdate(string entityId, Proto.TripUpdate tu)
        {
            if (tu.Trip is null)
            {
                Warn($"Add a trip descriptor to trip_update '{entityId}'");
                return null;
            }
            return new RtTripUpdate(
                entityId,
                Descriptor(tu.Trip, entityId),
                tu.Vehicle is { } v ? VehicleDescriptor(v) : null,
                [.. tu.StopTimeUpdate.Select(StopTimeUpdate)],
                tu.HasTimestamp ? Instant(tu.Timestamp, $"trip_update '{entityId}' timestamp") : null,
                tu.HasDelay ? tu.Delay : null,
                RtExtensions.None);
        }

        private RtStopTimeUpdate StopTimeUpdate(Proto.TripUpdate.Types.StopTimeUpdate stu) => new(
            stu.HasStopSequence ? checked((int)stu.StopSequence) : null,
            stu.HasStopId ? Text(stu.StopId) : null,
            stu.Arrival is { } arrival ? Event(arrival) : null,
            stu.Departure is { } departure ? Event(departure) : null,
            stu.HasScheduleRelationship
                ? stu.ScheduleRelationship switch
                {
                    Proto.TripUpdate.Types.StopTimeUpdate.Types.ScheduleRelationship.Scheduled => RtStopScheduleRelationship.Scheduled,
                    Proto.TripUpdate.Types.StopTimeUpdate.Types.ScheduleRelationship.Skipped => RtStopScheduleRelationship.Skipped,
                    Proto.TripUpdate.Types.StopTimeUpdate.Types.ScheduleRelationship.NoData => RtStopScheduleRelationship.NoData,
                    Proto.TripUpdate.Types.StopTimeUpdate.Types.ScheduleRelationship.Unscheduled => RtStopScheduleRelationship.Unscheduled,
                    _ => RtStopScheduleRelationship.Scheduled,
                }
                : RtStopScheduleRelationship.Scheduled,
            stu.StopTimeProperties is { HasAssignedStopId: true } props ? Text(props.AssignedStopId) : null,
            RtExtensions.None);

        private RtStopTimeEvent? Event(Proto.TripUpdate.Types.StopTimeEvent e)
        {
            int? delay = e.HasDelay ? e.Delay : null;
            var time = e.HasTime ? Instant(e.Time, "stop_time_event.time") : null;
            if (delay is null && time is null) return null;
            return new RtStopTimeEvent(delay, time, e.HasUncertainty ? e.Uncertainty : null);
        }

        public RtTripDescriptor Descriptor(Proto.TripDescriptor trip, string entityId)
        {
            ServiceTime? startTime = null;
            if (trip.HasStartTime && !string.IsNullOrWhiteSpace(trip.StartTime))
            {
                if (ServiceTime.TryParse(trip.StartTime.AsSpan().Trim(), out var parsed)) startTime = parsed;
                else Warn($"Check start_time of entity '{entityId}'; '{trip.StartTime}' is unparsable");
            }

            DateOnly? startDate = null;
            if (trip.HasStartDate && !string.IsNullOrWhiteSpace(trip.StartDate))
            {
                if (DateOnly.TryParseExact(trip.StartDate.Trim(), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                    startDate = date;
                else Warn($"Check start_date of entity '{entityId}'; '{trip.StartDate}' is unparsable");
            }

            return new RtTripDescriptor(
                trip.HasTripId ? Text(trip.TripId) : null,
                trip.HasRouteId ? Text(trip.RouteId) : null,
                trip.HasDirectionId ? checked((int)trip.DirectionId) : null,
                startTime,
                startDate,
                trip.HasScheduleRelationship ? TripRelationship(trip.ScheduleRelationship) : RtTripScheduleRelationship.Scheduled);
        }

        private static RtTripScheduleRelationship TripRelationship(Proto.TripDescriptor.Types.ScheduleRelationship value) => value switch
        {
            Proto.TripDescriptor.Types.ScheduleRelationship.Scheduled => RtTripScheduleRelationship.Scheduled,
#pragma warning disable CS0612
            Proto.TripDescriptor.Types.ScheduleRelationship.Added => RtTripScheduleRelationship.Added,
#pragma warning restore CS0612
            Proto.TripDescriptor.Types.ScheduleRelationship.Unscheduled => RtTripScheduleRelationship.Unscheduled,
            Proto.TripDescriptor.Types.ScheduleRelationship.Canceled => RtTripScheduleRelationship.Canceled,
            Proto.TripDescriptor.Types.ScheduleRelationship.Replacement => RtTripScheduleRelationship.Replacement,
            Proto.TripDescriptor.Types.ScheduleRelationship.Duplicated => RtTripScheduleRelationship.Duplicated,
            Proto.TripDescriptor.Types.ScheduleRelationship.Deleted => RtTripScheduleRelationship.Deleted,
            Proto.TripDescriptor.Types.ScheduleRelationship.New => RtTripScheduleRelationship.New,
            _ => RtTripScheduleRelationship.Scheduled,
        };

        private static RtVehicleDescriptor VehicleDescriptor(Proto.VehicleDescriptor v) => new(
            v.HasId ? Text(v.Id) : null,
            v.HasLabel ? Text(v.Label) : null,
            v.HasLicensePlate ? Text(v.LicensePlate) : null);

        public RtVehicle Vehicle(string entityId, Proto.VehiclePosition vp)
        {
            var carriages = vp.MultiCarriageDetails
                .Select((c, i) => new RtCarriage(
                    c.HasId ? Text(c.Id) : null,
                    c.HasLabel ? Text(c.Label) : null,
                    c.HasOccupancyStatus ? Occupancy(c.OccupancyStatus) : null,
                    c.HasOccupancyPercentage && c.OccupancyPercentage >= 0 ? c.OccupancyPercentage : null,
                    c.HasCarriageSequence ? checked((int)c.CarriageSequence) : i + 1))
                .OrderBy(c => c.Sequence)
                .ToArray();

            return new RtVehicle(
                entityId,
                vp.Trip is { } trip ? Descriptor(trip, entityId) : null,
                vp.Vehicle is { } v ? VehicleDescriptor(v) : null,
                vp.Position is { } p ? Position(p) : null,
                vp.HasCurrentStopSequence ? checked((int)vp.CurrentStopSequence) : null,
                vp.HasStopId ? Text(vp.StopId) : null,
                vp.HasCurrentStatus
                    ? vp.CurrentStatus switch
                    {
                        Proto.VehiclePosition.Types.VehicleStopStatus.IncomingAt => RtVehicleStopStatus.IncomingAt,
                        Proto.VehiclePosition.Types.VehicleStopStatus.StoppedAt => RtVehicleStopStatus.StoppedAt,
                        Proto.VehiclePosition.Types.VehicleStopStatus.InTransitTo => RtVehicleStopStatus.InTransitTo,
                        _ => null,
                    }
                    : null,
                vp.HasTimestamp ? Instant(vp.Timestamp, $"vehicle '{entityId}' timestamp") : null,
                vp.HasCongestionLevel
                    ? vp.CongestionLevel switch
                    {
                        Proto.VehiclePosition.Types.CongestionLevel.UnknownCongestionLevel => RtCongestionLevel.Unknown,
                        Proto.VehiclePosition.Types.CongestionLevel.RunningSmoothly => RtCongestionLevel.RunningSmoothly,
                        Proto.VehiclePosition.Types.CongestionLevel.StopAndGo => RtCongestionLevel.StopAndGo,
                        Proto.VehiclePosition.Types.CongestionLevel.Congestion => RtCongestionLevel.Congestion,
                        Proto.VehiclePosition.Types.CongestionLevel.SevereCongestion => RtCongestionLevel.SevereCongestion,
                        _ => null,
                    }
                    : null,
                vp.HasOccupancyStatus ? Occupancy(vp.OccupancyStatus) : null,
                vp.HasOccupancyPercentage ? checked((int)vp.OccupancyPercentage) : null,
                carriages,
                RtExtensions.None);
        }

        private static RtPosition? Position(Proto.Position p)
        {
            if (!p.HasLatitude || !p.HasLongitude) return null;
            double lat = p.Latitude, lon = p.Longitude;
            if (!double.IsFinite(lat) || !double.IsFinite(lon) || Math.Abs(lat) > 90 || Math.Abs(lon) > 180) return null;
            if (lat == 0 && lon == 0) return null;
            return new RtPosition(
                lat, lon,
                p.HasBearing && float.IsFinite(p.Bearing) ? p.Bearing : null,
                p.HasSpeed && float.IsFinite(p.Speed) ? p.Speed : null,
                p.HasOdometer && double.IsFinite(p.Odometer) ? p.Odometer : null);
        }

        private static RtOccupancyStatus? Occupancy(Proto.VehiclePosition.Types.OccupancyStatus value) => value switch
        {
            Proto.VehiclePosition.Types.OccupancyStatus.Empty => RtOccupancyStatus.Empty,
            Proto.VehiclePosition.Types.OccupancyStatus.ManySeatsAvailable => RtOccupancyStatus.ManySeatsAvailable,
            Proto.VehiclePosition.Types.OccupancyStatus.FewSeatsAvailable => RtOccupancyStatus.FewSeatsAvailable,
            Proto.VehiclePosition.Types.OccupancyStatus.StandingRoomOnly => RtOccupancyStatus.StandingRoomOnly,
            Proto.VehiclePosition.Types.OccupancyStatus.CrushedStandingRoomOnly => RtOccupancyStatus.CrushedStandingRoomOnly,
            Proto.VehiclePosition.Types.OccupancyStatus.Full => RtOccupancyStatus.Full,
            Proto.VehiclePosition.Types.OccupancyStatus.NotAcceptingPassengers => RtOccupancyStatus.NotAcceptingPassengers,
            Proto.VehiclePosition.Types.OccupancyStatus.NoDataAvailable => RtOccupancyStatus.NoDataAvailable,
            Proto.VehiclePosition.Types.OccupancyStatus.NotBoardable => RtOccupancyStatus.NotBoardable,
            _ => null,
        };

        public RtAlert Alert(string entityId, Proto.Alert alert)
        {
#pragma warning disable CS0612
            var shown = alert.ActivePeriod.Count > 0 ? alert.ActivePeriod : alert.CommunicationPeriod;
#pragma warning restore CS0612
            var periods = shown
                .Select(r => new RtTimeRange(
                    r.HasStart ? Instant(r.Start, $"alert '{entityId}' active_period.start") : null,
                    r.HasEnd ? Instant(r.End, $"alert '{entityId}' active_period.end") : null))
                .ToArray();

            var informed = new List<RtInformedEntity>();
            foreach (var selector in alert.InformedEntity)
            {
                var entity = new RtInformedEntity(
                    selector.HasAgencyId ? Text(selector.AgencyId) : null,
                    selector.HasRouteId ? Text(selector.RouteId) : null,
                    selector.HasRouteType ? selector.RouteType : null,
                    selector.HasDirectionId ? checked((int)selector.DirectionId) : null,
                    selector.Trip is { } trip ? Descriptor(trip, entityId) : null,
                    selector.HasStopId ? Text(selector.StopId) : null);
                if (entity is { AgencyId: null, RouteId: null, RouteType: null, DirectionId: null, Trip: null, StopId: null })
                {
                    Warn($"Set a field on each informed_entity of alert '{entityId}'");
                    continue;
                }
                informed.Add(entity);
            }

            return new RtAlert(
                entityId,
                periods,
                informed,
                alert.HasCause ? Cause(alert.Cause) : RtAlertCause.UnknownCause,
                alert.HasEffect ? Effect(alert.Effect) : RtAlertEffect.UnknownEffect,
                alert.HasSeverityLevel ? Severity(alert.SeverityLevel) : RtAlertSeverity.UnknownSeverity,
                Translated(alert.Url),
                Translated(alert.HeaderText),
                Translated(alert.DescriptionText),
                RtExtensions.None);
        }

        private static RtTranslatedString? Translated(Proto.TranslatedString? value)
        {
            if (value is null) return null;
            var translations = value.Translation
                .Where(t => t.HasText)
                .Select(t => new RtTranslation(t.Text, t.HasLanguage ? Text(t.Language) : null))
                .ToArray();
            return translations.Length == 0 ? null : new RtTranslatedString(translations);
        }

        private static RtAlertCause Cause(Proto.Alert.Types.Cause value) => value switch
        {
            Proto.Alert.Types.Cause.UnknownCause => RtAlertCause.UnknownCause,
            Proto.Alert.Types.Cause.OtherCause => RtAlertCause.OtherCause,
            Proto.Alert.Types.Cause.TechnicalProblem => RtAlertCause.TechnicalProblem,
            Proto.Alert.Types.Cause.Strike => RtAlertCause.Strike,
            Proto.Alert.Types.Cause.Demonstration => RtAlertCause.Demonstration,
            Proto.Alert.Types.Cause.Accident => RtAlertCause.Accident,
            Proto.Alert.Types.Cause.Holiday => RtAlertCause.Holiday,
            Proto.Alert.Types.Cause.Weather => RtAlertCause.Weather,
            Proto.Alert.Types.Cause.Maintenance => RtAlertCause.Maintenance,
            Proto.Alert.Types.Cause.Construction => RtAlertCause.Construction,
            Proto.Alert.Types.Cause.PoliceActivity => RtAlertCause.PoliceActivity,
            Proto.Alert.Types.Cause.MedicalEmergency => RtAlertCause.MedicalEmergency,
            Proto.Alert.Types.Cause.SpecialEvent => RtAlertCause.SpecialEvent,
            _ => RtAlertCause.UnknownCause,
        };

        private static RtAlertEffect Effect(Proto.Alert.Types.Effect value) => value switch
        {
            Proto.Alert.Types.Effect.NoService => RtAlertEffect.NoService,
            Proto.Alert.Types.Effect.ReducedService => RtAlertEffect.ReducedService,
            Proto.Alert.Types.Effect.SignificantDelays => RtAlertEffect.SignificantDelays,
            Proto.Alert.Types.Effect.Detour => RtAlertEffect.Detour,
            Proto.Alert.Types.Effect.AdditionalService => RtAlertEffect.AdditionalService,
            Proto.Alert.Types.Effect.ModifiedService => RtAlertEffect.ModifiedService,
            Proto.Alert.Types.Effect.OtherEffect => RtAlertEffect.OtherEffect,
            Proto.Alert.Types.Effect.UnknownEffect => RtAlertEffect.UnknownEffect,
            Proto.Alert.Types.Effect.StopMoved => RtAlertEffect.StopMoved,
            Proto.Alert.Types.Effect.NoEffect => RtAlertEffect.NoEffect,
            Proto.Alert.Types.Effect.AccessibilityIssue => RtAlertEffect.AccessibilityIssue,
            _ => RtAlertEffect.UnknownEffect,
        };

        private static RtAlertSeverity Severity(Proto.Alert.Types.SeverityLevel value) => value switch
        {
            Proto.Alert.Types.SeverityLevel.UnknownSeverity => RtAlertSeverity.UnknownSeverity,
            Proto.Alert.Types.SeverityLevel.Info => RtAlertSeverity.Info,
            Proto.Alert.Types.SeverityLevel.Warning => RtAlertSeverity.Warning,
            Proto.Alert.Types.SeverityLevel.Severe => RtAlertSeverity.Severe,
            _ => RtAlertSeverity.UnknownSeverity,
        };

        private static string? Text(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
