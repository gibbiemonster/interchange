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

using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Interchange.Api.Security;

internal static class ApiSecurityExtensions
{
    public const string RateLimitPolicy = "per-client";
    public const string PublicRateLimitPolicy = "public-per-ip";

    public static IServiceCollection AddInterchangeApiSecurity(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddOptions<ApiOptions>().Bind(configuration.GetSection(ApiOptions.Section));
        services.AddSingleton(sp => new ApiKeyMode(sp.GetRequiredService<IOptions<ApiOptions>>().Value.AllowAnonymous && environment.IsDevelopment()));
        services.AddRateLimiter(_ => { });
        services.AddOptions<RateLimiterOptions>().Configure<IOptions<ApiOptions>>((limiter, api) => ConfigureRateLimiter(limiter, api.Value.RateLimit));
        return services;
    }

    private static void ConfigureRateLimiter(RateLimiterOptions limiter, ApiOptions.RateLimitOptions rateLimit)
    {
        var burst = Math.Max(1, rateLimit.Burst);
        var perPeriod = Math.Max(1, rateLimit.PermitsPerMinute / 6);
        limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        limiter.OnRejected = (rejected, ct) =>
        {
            var retryAfter = rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait) ? wait : TimeSpan.FromSeconds(10);
            var response = rejected.HttpContext.Response;
            response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return TransportErrors.WriteAsync(response, StatusCodes.Status429TooManyRequests, TransportErrors.RateLimited, ct);
        };
        limiter.AddPolicy(RateLimitPolicy, context => RateLimitPartition.GetTokenBucketLimiter(
            PartitionKey(context),
            _ => new TokenBucketRateLimiterOptions
            {
                TokenLimit = burst,
                TokensPerPeriod = perPeriod,
                ReplenishmentPeriod = TimeSpan.FromSeconds(10),
                QueueLimit = 0,
                AutoReplenishment = true,
            }));
        limiter.AddPolicy(PublicRateLimitPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
            ClientIp(context),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, rateLimit.PublicPermitsPerMinute),
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true,
            }));
    }

    private static string PartitionKey(HttpContext context)
    {
        var client = context.User.FindFirst(ApiKeyMiddleware.ClientClaim)?.Value;
        if (client is not null && client != ApiKeyMiddleware.AnonymousClient) return "client:" + client;
        return ClientIp(context);
    }

    private static string ClientIp(HttpContext context) => "ip:" + (context.Connection.RemoteIpAddress?.ToString() ?? "unknown");
}
