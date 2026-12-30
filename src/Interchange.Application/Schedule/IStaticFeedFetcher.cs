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

using Interchange.Domain.Registry;

namespace Interchange.Application.Schedule;

public sealed class StaticFetchResponse : IAsyncDisposable
{
    private readonly Stream? _body;
    private readonly IAsyncDisposable? _owner;

    private StaticFetchResponse(bool notModified, Stream? body, string? etag, string? lastModified, IAsyncDisposable? owner)
    {
        IsNotModified = notModified;
        _body = body;
        ETag = etag;
        LastModified = lastModified;
        _owner = owner;
    }

    public static StaticFetchResponse NotModified(string? etag, string? lastModified) => new(true, null, etag, lastModified, null);

    public static StaticFetchResponse Content(Stream body, string? etag, string? lastModified, IAsyncDisposable? owner)
    {
        ArgumentNullException.ThrowIfNull(body);
        return new StaticFetchResponse(false, body, etag, lastModified, owner);
    }

    public bool IsNotModified { get; }

    public Stream Body => _body ?? throw new InvalidOperationException("Do not read the body of a 304 response.");

    public string? ETag { get; }

    public string? LastModified { get; }

    public async ValueTask DisposeAsync()
    {
        if (_body is not null) await _body.DisposeAsync();
        if (_owner is not null) await _owner.DisposeAsync();
    }
}

public sealed class StaticFetchException(string message) : Exception(message);

public interface IStaticFeedFetcher
{
    Task<StaticFetchResponse> FetchAsync(Feed feed, string? etag, string? lastModified, CancellationToken ct);
}
