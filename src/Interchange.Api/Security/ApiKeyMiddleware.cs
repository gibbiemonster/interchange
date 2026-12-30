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

using System.Collections.Concurrent;
using System.Security.Claims;
using Interchange.Api.Realtime;
using Interchange.Application.Access;
using Interchange.Domain.Access;

namespace Interchange.Api.Security;

internal sealed class ApiKeyMiddleware(RequestDelegate next, IApiClientStore clients, TimeProvider clock, ApiKeyMode mode)
{
    public const string Header = "X-Api-Key";
    public const string ClientClaim = "transit:client";
    public const string AnonymousClient = "anonymous";
    public static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(60);
    private const int MaxCachedKeys = 10_000;
    private static readonly string[] Protected = ["/graphql", TripUpdatesEndpoint.Prefix];

    private readonly ConcurrentDictionary<string, (DateTimeOffset Expires, string? Client)> _cache = new(StringComparer.Ordinal);

    public async Task InvokeAsync(HttpContext context)
    {
        if (!Protected.Any(prefix => context.Request.Path.StartsWithSegments(prefix)))
        {
            await next(context);
            return;
        }

        string? client;
        var key = context.Request.Headers[Header].ToString();
        if (key.Length == 0) client = mode.AllowAnonymous ? AnonymousClient : null;
        else client = await ClientAsync(key, context.RequestAborted);

        if (client is null)
        {
            await TransportErrors.WriteAsync(context.Response, StatusCodes.Status401Unauthorized, TransportErrors.Unauthenticated, context.RequestAborted);
            return;
        }

        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClientClaim, client)], authenticationType: "ApiKey"));
        await next(context);
    }

    private async Task<string?> ClientAsync(string key, CancellationToken ct)
    {
        var hash = ApiKey.Hash(key);
        var now = clock.GetUtcNow();
        if (_cache.TryGetValue(hash, out var cached) && cached.Expires > now) return cached.Client;

        var row = await clients.FindByKeyHashAsync(hash, ct);
        var client = row is { Enabled: true } ? row.Name : null;
        if (_cache.Count >= MaxCachedKeys) _cache.Clear();
        _cache[hash] = (now + CacheDuration, client);
        return client;
    }
}
