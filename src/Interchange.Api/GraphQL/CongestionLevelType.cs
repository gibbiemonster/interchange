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

internal sealed class CongestionLevelType() : MappedEnumType<RtCongestionLevel>("CongestionLevel",
    "Get the traffic around a vehicle.",
    (RtCongestionLevel.Unknown, "UNKNOWN", "Use when the traffic is not known."),
    (RtCongestionLevel.RunningSmoothly, "RUNNING_SMOOTHLY", "Use when the vehicle is moving normally."),
    (RtCongestionLevel.StopAndGo, "STOP_AND_GO", "Use when the vehicle moves slowly with stops."),
    (RtCongestionLevel.Congestion, "CONGESTION", "Use for heavy traffic."),
    (RtCongestionLevel.SevereCongestion, "SEVERE_CONGESTION", "Use for very heavy traffic in which the vehicle barely moves."));
