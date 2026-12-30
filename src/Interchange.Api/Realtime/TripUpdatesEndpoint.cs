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

using System.IO.Compression;
using Interchange.Api.Security;
using Interchange.Application.Query;
using Interchange.Application.Realtime;
using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;

namespace Interchange.Api.Realtime;

/// <summary>For the trip planner, so that agencies are only ever asked once, and it plans with the times riders see.</summary>
internal static class TripUpdatesEndpoint
{
    public const string Prefix = "/realtime";

    public static void MapTripUpdates(this WebApplication app) =>
        app.MapGet(Prefix + "/{feed}/trip-updates.pb", GetAsync).RequireRateLimiting(ApiSecurityExtensions.RateLimitPolicy);

    private static async Task<IResult> GetAsync(
        string feed, HttpContext http, FeedDirectory feeds, IRealtimeReader realtime, ITripUpdateFeed updates, TimeProvider clock, CancellationToken ct)
    {
        if (!FeedSlug.TryCreate(feed, out var slug) || await feeds.GetAsync(slug, ct) is not { } context) return Results.NotFound();
        if (await realtime.GetCurrentAsync(slug, ct) is not { } generation) return Results.NotFound();
        // Old times are worse than none: they'd send riders to trains that have gone.
        if (generation.Meta.Status(context.Feed.StalenessThreshold, clock.GetUtcNow()) != RealtimeStatus.Ok) return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        if (await updates.GetGzippedAsync(generation, ct) is not { } body) return Results.NotFound();

        http.Response.Headers.CacheControl = "private, no-store";
        http.Response.Headers.Vary = "Accept-Encoding";
        if (http.Request.Headers.AcceptEncoding.ToString().Contains("gzip", StringComparison.OrdinalIgnoreCase))
        {
            http.Response.Headers.ContentEncoding = "gzip";
            return Results.Bytes(body, "application/x-protobuf");
        }
        return Results.Stream(new GZipStream(new MemoryStream(body), CompressionMode.Decompress), "application/x-protobuf");
    }
}
