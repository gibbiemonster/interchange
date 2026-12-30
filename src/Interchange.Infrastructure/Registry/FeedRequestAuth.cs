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

using System.Security.Cryptography;
using System.Text;
using Interchange.Application.Registry;
using Interchange.Domain.Registry;

namespace Interchange.Infrastructure.Registry;

internal static class FeedRequestAuth
{
    public sealed record Applied(Uri Uri, string? HeaderName, string? HeaderValue, string? Error);

    public static async Task<Applied> ApplyAsync(Feed feed, Uri url, IFeedSecretReader secrets, TimeProvider clock, string what, CancellationToken ct)
    {
        if (feed.Auth.Kind == FeedAuthKind.None) return new Applied(url, null, null, null);

        var secret = await secrets.GetAsync(feed.Id, feed.Auth.SecretName!, ct);
        if (string.IsNullOrEmpty(secret))
            return new Applied(url, null, null, $"Add secret '{feed.Auth.SecretName}' for {what} to transit.feed_secrets.");
        return feed.Auth.Kind switch
        {
            FeedAuthKind.Header => new Applied(url, feed.Auth.Name!, secret, null),
            FeedAuthKind.QueryParameter => new Applied(WithQueryParameter(url, feed.Auth.Name!, secret), null, null, null),
            FeedAuthKind.TimestampedHash => new Applied(
                WithQueryParameter(url, feed.Auth.Name!, TimestampedHash(secret, clock.GetUtcNow())), null, null, null),
            _ => throw new ArgumentOutOfRangeException(nameof(feed), feed.Auth.Kind, "Check the auth kind; it is unknown."),
        };
    }

    public static bool TryAddHeader(HttpRequestMessage request, Applied applied) =>
        applied.HeaderName is null || request.Headers.TryAddWithoutValidation(applied.HeaderName, applied.HeaderValue);

    // Uppercase hex SHA-256 of the secret followed by the UTC minute as yyyyMMddTHHmmZ (STO's request signature).
    private static string TimestampedHash(string secret, DateTimeOffset now)
    {
        var stamp = now.UtcDateTime.ToString("yyyyMMdd'T'HHmm'Z'", System.Globalization.CultureInfo.InvariantCulture);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret + stamp)));
    }

    private static Uri WithQueryParameter(Uri uri, string name, string value)
    {
        var builder = new UriBuilder(uri);
        var pair = Uri.EscapeDataString(name) + "=" + Uri.EscapeDataString(value);
        var query = builder.Query.TrimStart('?');
        builder.Query = query.Length == 0 ? pair : query + "&" + pair;
        return builder.Uri;
    }
}
