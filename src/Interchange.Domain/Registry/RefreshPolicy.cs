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

using System.ComponentModel;
using Interchange.Domain.SharedKernel;

namespace Interchange.Domain.Registry;

public enum RefreshMode
{
    Manual,

    Interval,
}

public sealed record RefreshPolicy
{
    public RefreshMode Mode { get; }

    public TimeSpan? Interval { get; }

    private RefreshPolicy(RefreshMode mode, TimeSpan? interval)
    {
        Mode = mode;
        Interval = interval;
    }

    public static readonly TimeSpan MinimumInterval = TimeSpan.FromMinutes(5);

    public static RefreshPolicy Manual { get; } = new(RefreshMode.Manual, null);

    public static RefreshPolicy Every(TimeSpan interval)
    {
        if (interval < MinimumInterval)
            throw new DomainException($"Set the refresh interval to at least {MinimumInterval}, got {interval}.");
        return new RefreshPolicy(RefreshMode.Interval, interval);
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public static RefreshPolicy Rehydrate(RefreshMode mode, TimeSpan? interval) => mode switch
    {
        RefreshMode.Manual => Manual,
        RefreshMode.Interval => new RefreshPolicy(RefreshMode.Interval,
            interval ?? throw new ArgumentNullException(nameof(interval), "Provide the interval for an interval policy.")),
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Use a known refresh mode."),
    };

    public override string ToString() => Mode == RefreshMode.Manual ? "manual" : $"every {Interval}";
}
