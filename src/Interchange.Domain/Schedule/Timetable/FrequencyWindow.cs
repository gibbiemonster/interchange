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

using Interchange.Domain.SharedKernel;

namespace Interchange.Domain.Schedule.Timetable;

public sealed record FrequencyWindow
{
    public FrequencyWindow(ServiceTime start, ServiceTime end, int headwaySeconds, bool exactTimes)
    {
        if (end <= start) throw new DomainException($"Set frequency window end {end} after its start {start}.");
        if (headwaySeconds <= 0) throw new DomainException($"Set the frequency headway above zero, got {headwaySeconds}s.");
        Start = start;
        End = end;
        HeadwaySeconds = headwaySeconds;
        ExactTimes = exactTimes;
    }

    public static FrequencyWindow? TryCreate(int startSeconds, int? endSeconds, int? headwaySeconds, bool exactTimes)
    {
        if (startSeconds < 0 || endSeconds is not { } end || end <= startSeconds || headwaySeconds is not { } headway || headway <= 0)
            return null;
        return new FrequencyWindow(ServiceTime.FromSeconds(startSeconds), ServiceTime.FromSeconds(end), headway, exactTimes);
    }

    public ServiceTime Start { get; }
    public ServiceTime End { get; }
    public int HeadwaySeconds { get; }
    public bool ExactTimes { get; }

    public bool Contains(ServiceTime time) => time >= Start && time < End;
}
