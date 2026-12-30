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

[Flags]
public enum RealtimeFeedKinds
{
    None = 0,
    TripUpdates = 1,
    VehiclePositions = 2,
    Alerts = 4,
}

public sealed class RealtimeSource
{
    public RealtimeSourceId Id { get; private set; }
    public RealtimeFeedKinds Kinds { get; private set; }
    public Uri Url { get; private set; }
    public TimeSpan PollInterval { get; private set; }
    public bool Enabled { get; private set; }

    private RealtimeSource(RealtimeSourceId id, RealtimeFeedKinds kinds, Uri url, TimeSpan pollInterval, bool enabled)
    {
        Id = id;
        Kinds = kinds;
        Url = url;
        PollInterval = pollInterval;
        Enabled = enabled;
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public static RealtimeSource Rehydrate(RealtimeSourceId id, RealtimeFeedKinds kinds, Uri url, TimeSpan pollInterval, bool enabled) =>
        new(id, kinds, url, pollInterval, enabled);

    internal static RealtimeSource Create(RealtimeFeedKinds kinds, string url, TimeSpan pollInterval)
    {
        var source = new RealtimeSource(default, RealtimeFeedKinds.None, ValidateUrl(url), TimeSpan.Zero, enabled: true);
        source.Revise(kinds, url, pollInterval);
        return source;
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public void AssignId(RealtimeSourceId id)
    {
        if (id.Equals(default(RealtimeSourceId))) throw new DomainException("Assign a non-empty realtime source id.");
        if (!Id.Equals(default(RealtimeSourceId))) throw new DomainException($"Do not reassign the realtime source: it already has id {Id}.");
        Id = id;
    }

    internal void Revise(RealtimeFeedKinds kinds, string url, TimeSpan pollInterval)
    {
        if (kinds == RealtimeFeedKinds.None || (kinds & ~(RealtimeFeedKinds.TripUpdates | RealtimeFeedKinds.VehiclePositions | RealtimeFeedKinds.Alerts)) != 0)
            throw new DomainException($"Provide at least one known realtime source kind, got {kinds}.");
        if (pollInterval < TimeSpan.FromSeconds(1) || pollInterval.Ticks % TimeSpan.TicksPerSecond != 0)
            throw new DomainException($"Set the poll interval to a whole number of seconds >= 1, got {pollInterval}.");
        Kinds = kinds;
        Url = ValidateUrl(url);
        PollInterval = pollInterval;
    }

    internal void SetEnabled(bool enabled) => Enabled = enabled;

    private static Uri ValidateUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new DomainException($"Use an absolute http(s) URL for the realtime source, got '{url}'.");
        return uri;
    }
}
