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

using Interchange.Domain.Realtime;

namespace Interchange.Api.GraphQL;

internal sealed class AlertCauseType() : MappedEnumType<RtAlertCause>("AlertCause",
    "Get why an alert was issued. Values follow GTFS Realtime.",
    (RtAlertCause.UnknownCause, "UNKNOWN_CAUSE", "Use when the cause is not known."),
    (RtAlertCause.OtherCause, "OTHER_CAUSE", "Use for a cause not listed here."),
    (RtAlertCause.TechnicalProblem, "TECHNICAL_PROBLEM", "Use for an equipment or signal problem."),
    (RtAlertCause.Strike, "STRIKE", "Use for a staff strike."),
    (RtAlertCause.Demonstration, "DEMONSTRATION", "Use for a demonstration or protest."),
    (RtAlertCause.Accident, "ACCIDENT", "Use for an accident."),
    (RtAlertCause.Holiday, "HOLIDAY", "Use for holiday service."),
    (RtAlertCause.Weather, "WEATHER", "Use for weather."),
    (RtAlertCause.Maintenance, "MAINTENANCE", "Use for planned maintenance."),
    (RtAlertCause.Construction, "CONSTRUCTION", "Use for construction work."),
    (RtAlertCause.PoliceActivity, "POLICE_ACTIVITY", "Use for police activity."),
    (RtAlertCause.MedicalEmergency, "MEDICAL_EMERGENCY", "Use for a medical emergency."),
    (RtAlertCause.SpecialEvent, "SPECIAL_EVENT", "Use for a special event."));
