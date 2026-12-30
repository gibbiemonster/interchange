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
using System.Text.Json;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;
using Interchange.Api.Security;
using Interchange.Application.Query;
using Interchange.Application.Registry;
using Interchange.Domain.Realtime;

namespace Interchange.Api.Public;

internal static class PublicFeedsEndpoint
{
    public const string Route = "/public/feeds";
    public const string CorsPolicy = "public-feeds";
    public const string CacheControl = "public, max-age=60";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static IServiceCollection AddPublicFeeds(this IServiceCollection services)
    {
        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IOptions<ApiOptions>>((cors, api) =>
            cors.AddPolicy(CorsPolicy, policy => policy.WithOrigins([.. api.Value.PublicOriginList]).WithMethods(HttpMethods.Get)));
        return services;
    }

    public static IEndpointConventionBuilder MapPublicFeeds(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(Route, GetAsync)
            .RequireCors(CorsPolicy)
            .RequireRateLimiting(ApiSecurityExtensions.PublicRateLimitPolicy);

    private static async Task<IResult> GetAsync(PublicFeedListHandler handler, HttpResponse response, CancellationToken ct)
    {
        var list = await handler.HandleAsync(ct);
        response.Headers.CacheControl = CacheControl;
        return Results.Json(FeedListJson.From(list), JsonOptions);
    }

    private sealed record FeedListJson(string GeneratedAt, IReadOnlyList<FeedJson> Feeds)
    {
        public static FeedListJson From(PublicFeedList list) => new(Instant(list.GeneratedAt), [.. list.Feeds.Select(FeedJson.From)]);
    }

    private sealed record FeedJson(
        string Slug,
        string Name,
        OrgJson Org,
        string? Timezone,
        DateOnly? ServiceStartDate,
        DateOnly? ServiceEndDate,
        string RealtimeStatus,
        string? LastRealtimeAt)
    {
        public static FeedJson From(PublicFeed feed) => new(
            feed.Slug.Value,
            feed.Name,
            OrgJson.From(feed.Org),
            feed.Timezone,
            feed.ServiceStartDate,
            feed.ServiceEndDate,
            StatusName(feed.RealtimeStatus),
            feed.LastRealtimeAt is { } at ? Instant(at) : null);
    }

    private sealed record OrgJson(string Slug, string Name, string? Region, string? Website, string? Attribution)
    {
        public static OrgJson From(OrgRow org) => new(org.Slug, org.Name, org.Region, org.Website, org.Attribution);
    }

    private static string Instant(DateTimeOffset value) =>
        value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private static string StatusName(RealtimeStatus status) => status switch
    {
        RealtimeStatus.Ok => "OK",
        RealtimeStatus.Stale => "STALE",
        RealtimeStatus.Down => "DOWN",
        RealtimeStatus.None => "NONE",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };
}
