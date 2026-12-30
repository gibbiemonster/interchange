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
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule.Routes;
using Interchange.Domain.SharedKernel;

namespace Interchange.Domain.Quirks;

public abstract class FeedQuirks
{
    public const string DefaultDecoder = "gtfs-rt";

    public abstract string Name { get; }

    public virtual string Decoder => DefaultDecoder;

    public virtual RtFeedSnapshot Normalize(RtFeedSnapshot snapshot) => snapshot;

    public virtual RoutePresentation Present(RouteFacts route, RoutePresentation computed) => computed;

    /// <summary>Routes with the same key are one line to riders, and a stop lists them once.</summary>
    public virtual string LineKey(RouteFacts route) => route.RouteId;

    public static FeedQuirks None { get; } = new NoQuirks();

    public static FeedQuirks Resolve(IEnumerable<FeedQuirks> registered, QuirkSet? quirks) =>
        Find(registered, quirks) ?? None;

    public static bool TryResolve(IEnumerable<FeedQuirks> registered, QuirkSet? quirks, out FeedQuirks resolved)
    {
        var found = Find(registered, quirks);
        resolved = found ?? None;
        return quirks is null || found is not null;
    }

    public static void EnsureKnown(IEnumerable<FeedQuirks> registered, QuirkSet? quirks)
    {
        ArgumentNullException.ThrowIfNull(registered);
        if (quirks is null || Find(registered, quirks) is not null) return;
        throw new DomainException($"Use a known quirk set; '{quirks}' is unknown. Known: {string.Join(", ", registered.Select(q => q.Name))}.");
    }

    private static FeedQuirks? Find(IEnumerable<FeedQuirks> registered, QuirkSet? quirks) =>
        quirks is null ? null : registered.FirstOrDefault(q => string.Equals(q.Name, quirks.Name, StringComparison.Ordinal));

    private sealed class NoQuirks : FeedQuirks
    {
        public override string Name => "none";
    }
}
