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

internal sealed class AlertEffectType() : MappedEnumType<RtAlertEffect>("AlertEffect",
    "Get what an alert means for riders. Values follow GTFS Realtime.",
    (RtAlertEffect.NoService, "NO_SERVICE", "Use when there is no service."),
    (RtAlertEffect.ReducedService, "REDUCED_SERVICE", "Use when there is less service than usual."),
    (RtAlertEffect.SignificantDelays, "SIGNIFICANT_DELAYS", "Use for significant delays."),
    (RtAlertEffect.Detour, "DETOUR", "Use when service takes a different path."),
    (RtAlertEffect.AdditionalService, "ADDITIONAL_SERVICE", "Use when there is more service than usual."),
    (RtAlertEffect.ModifiedService, "MODIFIED_SERVICE", "Use when service differs from the usual pattern."),
    (RtAlertEffect.OtherEffect, "OTHER_EFFECT", "Use for an effect not listed here."),
    (RtAlertEffect.UnknownEffect, "UNKNOWN_EFFECT", "Use when the effect is not known."),
    (RtAlertEffect.StopMoved, "STOP_MOVED", "Use when a stop is temporarily in a different place."),
    (RtAlertEffect.NoEffect, "NO_EFFECT", "Use for information only, when service is not affected."),
    (RtAlertEffect.AccessibilityIssue, "ACCESSIBILITY_ISSUE", "Use when step-free access is affected, for example by an elevator outage."));
