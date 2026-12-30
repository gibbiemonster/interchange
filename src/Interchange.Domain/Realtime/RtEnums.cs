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

namespace Interchange.Domain.Realtime;

public enum RtIncrementality
{
    FullDataset,
    Differential,
}

public enum RtTripScheduleRelationship
{
    Scheduled,

    Added,

    Unscheduled,

    Canceled,

    Replacement,

    Duplicated,

    Deleted,

    New,
}

public enum RtStopScheduleRelationship
{
    Scheduled,
    Skipped,
    NoData,

    Unscheduled,
}

public enum RtVehicleStopStatus
{
    IncomingAt,
    StoppedAt,
    InTransitTo,
}

public enum RtCongestionLevel
{
    Unknown,
    RunningSmoothly,
    StopAndGo,
    Congestion,
    SevereCongestion,
}

public enum RtOccupancyStatus
{
    Empty,
    ManySeatsAvailable,
    FewSeatsAvailable,
    StandingRoomOnly,
    CrushedStandingRoomOnly,
    Full,
    NotAcceptingPassengers,
    NoDataAvailable,
    NotBoardable,
}

public enum RtAlertCause
{
    UnknownCause,
    OtherCause,
    TechnicalProblem,
    Strike,
    Demonstration,
    Accident,
    Holiday,
    Weather,
    Maintenance,
    Construction,
    PoliceActivity,
    MedicalEmergency,
    SpecialEvent,
}

public enum RtAlertEffect
{
    NoService,
    ReducedService,
    SignificantDelays,
    Detour,
    AdditionalService,
    ModifiedService,
    OtherEffect,
    UnknownEffect,
    StopMoved,
    NoEffect,
    AccessibilityIssue,
}

public enum RtAlertSeverity
{
    UnknownSeverity,
    Info,
    Warning,
    Severe,
}
