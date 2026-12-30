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

using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Configuration;
using Interchange.Application.Registry;
using Interchange.Application.Schedule;
using Interchange.Domain.Registry;
using Interchange.Infrastructure.Registry;

namespace Interchange.Infrastructure.Schedule;

internal sealed class StaticFetchOptions
{
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(10);

    public long MaxBytes { get; init; } = 1024L * 1024 * 1024;

    public static StaticFetchOptions From(IConfiguration configuration)
    {
        var options = new StaticFetchOptions();
        if (double.TryParse(configuration["Interchange:StaticFetch:TimeoutSeconds"], System.Globalization.CultureInfo.InvariantCulture, out var seconds) && seconds > 0)
            options = new StaticFetchOptions { Timeout = TimeSpan.FromSeconds(seconds), MaxBytes = options.MaxBytes };
        if (long.TryParse(configuration["Interchange:StaticFetch:MaxMegabytes"], System.Globalization.CultureInfo.InvariantCulture, out var megabytes) && megabytes > 0)
            options = new StaticFetchOptions { Timeout = options.Timeout, MaxBytes = megabytes * 1024 * 1024 };
        return options;
    }
}

internal sealed class HttpStaticFeedFetcher(HttpClient http, IFeedSecretReader secrets, StaticFetchOptions options, TimeProvider clock) : IStaticFeedFetcher
{
    public const string HttpClientName = "interchange-static";

    public async Task<StaticFetchResponse> FetchAsync(Feed feed, string? etag, string? lastModified, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(feed);
        var what = $"the static source of feed '{feed.Slug}'";
        var url = feed.StaticSource?.Url ?? throw new StaticFetchException($"Set a static source URL for feed '{feed.Slug}'.");

        var auth = await FeedRequestAuth.ApplyAsync(feed, url, secrets, clock, what, ct);
        if (auth.Error is not null) throw new StaticFetchException(auth.Error);

        using var request = new HttpRequestMessage(HttpMethod.Get, auth.Uri);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/zip"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream", 0.9));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*", 0.1));
        if (!FeedRequestAuth.TryAddHeader(request, auth))
            throw new StaticFetchException($"Use a valid request header name for {what}; '{auth.HeaderName}' is not valid.");
        if (!string.IsNullOrEmpty(etag)) request.Headers.TryAddWithoutValidation("If-None-Match", etag);
        if (!string.IsNullOrEmpty(lastModified)) request.Headers.TryAddWithoutValidation("If-Modified-Since", lastModified);

        var deadline = new CancellationTokenSource(options.Timeout);
        var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, deadline.Token);
        HttpResponseMessage? response = null;
        try
        {
            response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            var newEtag = response.Headers.ETag?.ToString();
            var newLastModified = response.Content.Headers.TryGetValues("Last-Modified", out var values) ? values.FirstOrDefault() : null;

            if (response.StatusCode == HttpStatusCode.NotModified)
            {
                Dispose(response, linked, deadline);
                return StaticFetchResponse.NotModified(newEtag, newLastModified);
            }
            if (!response.IsSuccessStatusCode)
                throw new StaticFetchException($"Check {what}; it returned HTTP {(int)response.StatusCode} ({response.StatusCode}).");
            if (response.Content.Headers.ContentLength is { } length && length > options.MaxBytes)
                throw new StaticFetchException($"Use an archive from {what} of at most {options.MaxBytes} bytes; this one is {length} bytes.");

            var body = await response.Content.ReadAsStreamAsync(linked.Token);
            var guarded = new GuardedDownloadStream(body, options.MaxBytes, linked.Token, deadline.Token, ct, options.Timeout, what);
            return StaticFetchResponse.Content(guarded, newEtag, newLastModified, new Owner(response, linked, deadline));
        }
        catch (Exception ex)
        {
            Dispose(response, linked, deadline);
            if (ex is not StaticFetchException && Translate(ex, ct, deadline.Token, options.Timeout, what) is { } translated) throw translated;
            throw;
        }
    }

    internal static StaticFetchException? Translate(Exception ex, CancellationToken caller, CancellationToken deadline, TimeSpan timeout, string what) => ex switch
    {
        OperationCanceledException when caller.IsCancellationRequested => null,
        OperationCanceledException when deadline.IsCancellationRequested =>
            new StaticFetchException($"Check the connection to {what}; it timed out after {timeout.TotalSeconds:0} s."),
        OperationCanceledException => new StaticFetchException($"Retry the request for {what}; it was canceled."),
        HttpRequestException http => new StaticFetchException(
            $"Check the connection to {what}; transport error ({http.HttpRequestError}{(http.StatusCode is { } code ? $", HTTP {(int)code}" : "")})."),
        IOException => new StaticFetchException($"Check the connection to {what}; it closed while reading."),
        _ => new StaticFetchException($"Check {what}; unexpected {ex.GetType().Name} while fetching it."),
    };

    private static void Dispose(HttpResponseMessage? response, CancellationTokenSource linked, CancellationTokenSource deadline)
    {
        response?.Dispose();
        linked.Dispose();
        deadline.Dispose();
    }

    private sealed class Owner(HttpResponseMessage response, CancellationTokenSource linked, CancellationTokenSource deadline) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            Dispose(response, linked, deadline);
            return ValueTask.CompletedTask;
        }
    }
}

internal sealed class GuardedDownloadStream(
    Stream inner, long maxBytes, CancellationToken download, CancellationToken deadline, CancellationToken caller, TimeSpan timeout, string what)
    : Stream
{
    private long _read;

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => _read; set => throw new NotSupportedException(); }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(download, cancellationToken);
        int read;
        try
        {
            read = await inner.ReadAsync(buffer, linked.Token);
        }
        catch (Exception ex) when (ex is not StaticFetchException && !cancellationToken.IsCancellationRequested
                                   && HttpStaticFeedFetcher.Translate(ex, caller, deadline, timeout, what) is { } translated)
        {
            throw translated;
        }
        return Count(read);
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer, offset, count, CancellationToken.None).GetAwaiter().GetResult();

    private int Count(int read)
    {
        _read += read;
        if (_read > maxBytes) throw new StaticFetchException($"Use an archive from {what} of at most {maxBytes} bytes.");
        return read;
    }

    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing) inner.Dispose();
        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        await inner.DisposeAsync();
        await base.DisposeAsync();
    }
}
