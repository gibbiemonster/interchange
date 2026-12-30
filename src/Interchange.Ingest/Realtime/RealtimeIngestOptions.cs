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

namespace Interchange.Ingest.Realtime;

internal sealed class RealtimeIngestOptions
{
    public const string Section = "Interchange:Ingest:Realtime";

    public TimeSpan RereadInterval { get; set; } = TimeSpan.FromMinutes(5);

    public TimeSpan ChangeDebounce { get; set; } = TimeSpan.FromSeconds(1);

    public TimeSpan MaxPollTimeout { get; set; } = TimeSpan.FromSeconds(20);

    public TimeSpan MinLeaseTtl { get; set; } = TimeSpan.FromSeconds(30);

    public TimeSpan BackoffBase { get; set; } = TimeSpan.FromSeconds(2);

    public TimeSpan BackoffCap { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>How many timetables load at once. They share a small server's processors with Postgres.</summary>
    public int WarmUpConcurrency { get; set; } = 2;

    public string[] Feeds { get; set; } = [];
}

internal static class PollBackoff
{
    public static TimeSpan After(int consecutiveFailures, TimeSpan @base, TimeSpan cap)
    {
        if (consecutiveFailures <= 0) return TimeSpan.Zero;
        var exponent = Math.Min(consecutiveFailures - 1, 30);
        var ticks = @base.Ticks * Math.Pow(2, exponent);
        return ticks >= cap.Ticks ? cap : TimeSpan.FromTicks((long)ticks);
    }
}
