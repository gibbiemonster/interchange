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
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Interchange.Application.Query;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule.Maps;
using Interchange.Domain.Schedule.Timetable;

namespace Interchange.Infrastructure.Planning;

internal sealed class MotisOptions
{
    public const string Section = "Interchange:Planner";

    /// <summary>Where MOTIS answers. Without it, nothing can be planned.</summary>
    public Uri? Url { get; init; }

    /// <summary>Whether MOTIS was given OpenStreetMap data for the area.</summary>
    public bool HasStreets { get; init; }

    public static MotisOptions From(IConfiguration configuration) => new()
    {
        Url = Uri.TryCreate(configuration[$"{Section}:Url"], UriKind.Absolute, out var url) ? url : null,
        HasStreets = configuration.GetValue($"{Section}:HasStreets", false),
    };
}

/// <summary>
/// Asks MOTIS. Its datasets are named after Interchange's feeds, so its IDs are "{feed}_{stop}" and "{date}_{start}_{feed}_{trip}".
/// </summary>
internal sealed class MotisRouter(HttpClient http, MotisOptions options, ILogger<MotisRouter> logger) : ITripRouter
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(8);

    /// <summary>How far to look for stops when there are no streets to follow, in meters.</summary>
    private const int Reach = 1500;

    /// <summary>
    /// How long a walk to the first stop or from the last may be. MOTIS stops at 15 minutes, which leaves
    /// one in five trips in New York, where only the subway is known, without an answer.
    /// </summary>
    private static readonly TimeSpan LongestWalk = TimeSpan.FromMinutes(30);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public bool WalksFollowStreets => options.HasStreets;

    public async Task<IReadOnlyList<RoutedOption>> FindAsync(RouteSearch search, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(search);
        if (options.Url is null) throw new TripRouterUnavailableException("Set up a trip planner; none is configured.");
        var query = new List<(string Name, string Value)>
        {
            ("fromPlace", Place(search.From)),
            ("toPlace", Place(search.To)),
            ("time", search.Time.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)),
            ("arriveBy", search.ArriveBy ? "true" : "false"),
            ("numItineraries", Number(search.Limit)),
            ("minTransferTime", Number(search.ChangeMinutes)),
            ("maxPreTransitTime", Number((int)LongestWalk.TotalSeconds)),
            ("maxPostTransitTime", Number((int)LongestWalk.TotalSeconds)),
            // One leg per trip, even when the vehicle carries on as another, so each can be looked up.
            ("joinInterlinedLegs", "false"),
            // The way each walk goes, which nobody here looks at, is nearly all of the answer.
            ("detailedLegs", "false"),
            ("detailedTransfers", "false"),
        };
        if (!options.HasStreets) query.Add(("radius", Number(Reach)));
        var address = new Uri(options.Url, "/api/v6/plan?" + string.Join('&', query.Select(q => $"{q.Name}={Uri.EscapeDataString(q.Value)}")));
        try
        {
            // The address says where the rider is, so it's kept out of logs and errors.
            using var response = await http.GetAsync(address, ct);
            if (!response.IsSuccessStatusCode) throw Unavailable($"HTTP {(int)response.StatusCode}");
            var plan = await response.Content.ReadFromJsonAsync<Plan>(Json, ct) ?? throw Unavailable("an empty answer");
            return [.. plan.Itineraries.Select(Option).OfType<RoutedOption>()];
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw Unavailable("a timeout");
        }
        catch (HttpRequestException ex)
        {
            throw Unavailable(ex.HttpRequestError.ToString());
        }
        catch (JsonException)
        {
            throw Unavailable("an answer that couldn't be read");
        }
    }

    private TripRouterUnavailableException Unavailable(string reason)
    {
        logger.LogWarning("Check the trip planner; it failed: {Reason}", reason);
        return new TripRouterUnavailableException("Check the trip planner; it is not answering.");
    }

    private static string Place(TripEnd end) => end.Point is { } p
        ? string.Create(CultureInfo.InvariantCulture, $"{p.Lat:0.######},{p.Lon:0.######}")
        : $"{end.Feed}_{end.StopId}";

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Null when it has a leg Interchange couldn't show, such as a trip of a feed it doesn't know.</summary>
    private static RoutedOption? Option(Itinerary itinerary)
    {
        var legs = new List<RoutedLeg>(itinerary.Legs.Count);
        foreach (var leg in itinerary.Legs)
        {
            RoutedTrip? trip = null;
            if (leg.Mode != "WALK" && !TryParseTrip(leg.TripId, out trip)) return null;
            legs.Add(new RoutedLeg(Stop(leg.From), Stop(leg.To), leg.ScheduledStartTime, leg.ScheduledEndTime, trip, leg.InterlineWithPreviousLeg));
        }
        return legs.Count > 0 ? new RoutedOption(legs) : null;
    }

    private static RoutedStop Stop(PlaceDto place)
    {
        var at = new MapPoint(place.Lat, place.Lon);
        return place.StopId?.Split('_', 2) is [var tag, var id] && FeedSlug.TryCreate(tag, out var feed)
            ? new RoutedStop(feed, id, place.Name, at)
            : new RoutedStop(null, null, null, at);
    }

    internal static bool TryParseTrip(string? id, out RoutedTrip? trip)
    {
        trip = null;
        if (id?.Split('_', 4) is not [var date, var start, var tag, var tripId] || tripId.Length == 0) return false;
        if (!DateOnly.TryParseExact(date, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) return false;
        if (!FeedSlug.TryCreate(tag, out var feed)) return false;
        trip = new RoutedTrip(feed, tripId, day, ServiceTime.TryParse(start + ":00", out var time) ? time : null);
        return true;
    }

    private sealed record Plan(IReadOnlyList<Itinerary> Itineraries);

    private sealed record Itinerary(IReadOnlyList<LegDto> Legs);

    private sealed record LegDto(
        string Mode, PlaceDto From, PlaceDto To, DateTimeOffset ScheduledStartTime, DateTimeOffset ScheduledEndTime, string? TripId,
        bool InterlineWithPreviousLeg);

    private sealed record PlaceDto(string? Name, string? StopId, double Lat, double Lon);
}
