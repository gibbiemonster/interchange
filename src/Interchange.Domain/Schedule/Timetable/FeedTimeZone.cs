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
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace Interchange.Domain.Schedule.Timetable;

public static class FeedTimeZone
{
    private static readonly ConcurrentDictionary<string, TimeZoneInfo> Cache = new(StringComparer.Ordinal);

    public static TimeZoneInfo Resolve(string ianaId)
    {
        if (string.IsNullOrWhiteSpace(ianaId)) throw new DomainException("Provide a non-empty IANA timezone id for the feed.");
        return TryResolve(ianaId, out var zone) ? zone : throw new DomainException($"Use a known IANA timezone for the feed; '{ianaId}' is unknown.");
    }

    public static bool TryResolve(string? ianaId, [NotNullWhen(true)] out TimeZoneInfo? zone)
    {
        zone = null;
        if (string.IsNullOrWhiteSpace(ianaId)) return false;
        if (Cache.TryGetValue(ianaId, out zone)) return true;
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(ianaId, out var found)) return false;
        zone = Cache.GetOrAdd(ianaId, found);
        return true;
    }
}
