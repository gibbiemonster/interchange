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

using System.Globalization;
using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;

namespace Interchange.Infrastructure.Redis;

internal static class RedisKeys
{
    public static readonly TimeSpan GenerationTtl = GenerationLifetime.Minimum;

    public static TimeSpan GenerationTtlFor(RealtimeMeta meta) => GenerationLifetime.For(meta);

    public static readonly TimeSpan RetiredGenerationTtl = TimeSpan.FromSeconds(60);

    public static readonly TimeSpan ServiceIdsTtl = TimeSpan.FromHours(48);


    public static string Generation(FeedSlug feed) => $"rt:{feed.Value}:gen";

    public static string GenerationSequence(FeedSlug feed) => $"rt:{feed.Value}:seq";

    public static string GenerationPrefix(FeedSlug feed, long generation) => $"rt:{feed.Value}:g{N(generation)}:";


    public static string Meta(FeedSlug feed, long generation) => GenerationPrefix(feed, generation) + "meta";

    public static string Trip(FeedSlug feed, long generation, string tripInstanceKey) =>
        GenerationPrefix(feed, generation) + "trip:" + tripInstanceKey;

    public static string StopTrips(FeedSlug feed, long generation, string stopId) =>
        GenerationPrefix(feed, generation) + "stop:" + stopId;

    public static string Vehicle(FeedSlug feed, long generation, string vehicleKey) =>
        GenerationPrefix(feed, generation) + "veh:" + vehicleKey;

    public static string VehicleGeo(FeedSlug feed, long generation) => GenerationPrefix(feed, generation) + "vehgeo";

    /// <summary>Every live trip as one GTFS-realtime file, gzipped.</summary>
    public static string TripUpdates(FeedSlug feed, long generation) => GenerationPrefix(feed, generation) + "trip-updates";

    public static string Alerts(FeedSlug feed, long generation) => GenerationPrefix(feed, generation) + "alerts";

    public static string AlertsByRoute(FeedSlug feed, long generation, string routeId) =>
        GenerationPrefix(feed, generation) + "alerts:route:" + routeId;

    public static string AlertsByStop(FeedSlug feed, long generation, string stopId) =>
        GenerationPrefix(feed, generation) + "alerts:stop:" + stopId;

    public static string AlertsByTrip(FeedSlug feed, long generation, string tripId) =>
        GenerationPrefix(feed, generation) + "alerts:trip:" + tripId;

    public static string AlertsByAgency(FeedSlug feed, long generation, string agencyId) =>
        GenerationPrefix(feed, generation) + "alerts:agency:" + agencyId;


    public static string RealtimeLease(FeedSlug feed) => $"lease:rt:{feed.Value}";

    public static string ServiceIds(FeedSlug feed, long feedVersionId, DateOnly date) =>
        $"svc:{feed.Value}:v{N(feedVersionId)}:{date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";

    /// <summary>Until the same hour tomorrow, so a stop someone uses daily stays; the rest makes room.</summary>
    public static readonly TimeSpan StopHourTtl = TimeSpan.FromHours(26);

    /// <summary>Version ids are unique across feeds.</summary>
    public static string StopHour(long feedVersionId, string services, int hour, string stopId) =>
        $"sched:v{N(feedVersionId)}:{services}:{N(hour)}:{stopId}";

    private static string N(long value) => value.ToString(CultureInfo.InvariantCulture);
}
