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

using System.Net.Http.Headers;
using Interchange.Application.Realtime;
using Interchange.Application.Registry;
using Interchange.Domain.Registry;
using Interchange.Infrastructure.Registry;

namespace Interchange.Infrastructure.Realtime;

internal sealed class HttpRealtimeFetcher(HttpClient http, IFeedSecretReader secrets, TimeProvider clock) : IRealtimeFetcher
{
    public const string HttpClientName = "interchange-realtime";

    public static readonly TimeSpan TransportTimeout = TimeSpan.FromSeconds(25);

    public const int MaxResponseBytes = 64 * 1024 * 1024;

    public async Task<RealtimeFetchResult> FetchAsync(Feed feed, RealtimeSource source, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(feed);
        ArgumentNullException.ThrowIfNull(source);
        var what = $"realtime source {source.Id} of feed '{feed.Slug}'";

        var auth = await FeedRequestAuth.ApplyAsync(feed, source.Url, secrets, clock, what, ct);
        if (auth.Error is not null) throw new RealtimeFetchException(auth.Error);

        using var request = new HttpRequestMessage(HttpMethod.Get, auth.Uri);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/x-protobuf"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream", 0.9));
        // Some agencies label theirs as something else, and answer 406 to anyone who wouldn't take that.
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*", 0.1));
        if (!FeedRequestAuth.TryAddHeader(request, auth))
            throw new RealtimeFetchException($"Use a valid request header name for {what}; '{auth.HeaderName}' is not valid.");

        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode)
                throw new RealtimeFetchException($"Check {what}; it returned HTTP {(int)response.StatusCode} ({response.StatusCode}).");
            if (response.Content.Headers.ContentLength is > MaxResponseBytes)
                throw new RealtimeFetchException($"Use a response from {what} of at most {MaxResponseBytes} bytes.");
            var body = await response.Content.ReadAsByteArrayAsync(ct);
            if (body.Length > MaxResponseBytes)
                throw new RealtimeFetchException($"Use a response from {what} of at most {MaxResponseBytes} bytes.");
            return new RealtimeFetchResult(body, clock.GetUtcNow());
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new RealtimeFetchException($"Check the connection to {what}; it timed out after {http.Timeout.TotalSeconds:0} s.");
        }
        catch (HttpRequestException ex)
        {
            var status = ex.StatusCode is { } code ? $", HTTP {(int)code}" : "";
            throw new RealtimeFetchException($"Check the connection to {what}; transport error ({ex.HttpRequestError}{status}).");
        }
        catch (IOException)
        {
            throw new RealtimeFetchException($"Check the connection to {what}; it closed while reading.");
        }
    }
}
