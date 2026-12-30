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

using System.ComponentModel;
using Interchange.Domain.Registry;
using Interchange.Domain.SharedKernel;

namespace Interchange.Domain.Schedule;

public enum StaticImportKind
{
    Refresh,

    Upload,
}

public sealed class StaticImportRequest : AggregateRoot<StaticImportRequestId>
{
    public FeedId FeedId { get; }
    public StaticImportKind Kind { get; }
    public ContentHash? Archive { get; }
    public string RequestedBy { get; }
    public DateTimeOffset RequestedAt { get; }

    private StaticImportRequest(
        StaticImportRequestId id, FeedId feedId, StaticImportKind kind, ContentHash? archive, string requestedBy, DateTimeOffset requestedAt)
        : base(id)
    {
        FeedId = feedId;
        Kind = kind;
        Archive = archive;
        RequestedBy = requestedBy;
        RequestedAt = requestedAt;
    }

    public static StaticImportRequest Refresh(Feed feed, string requestedBy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(feed);
        if (feed.StaticSource is null) throw new DomainException("Give the feed a static URL before requesting an import.");
        return Create(feed.Id, StaticImportKind.Refresh, null, requestedBy, now);
    }

    public static StaticImportRequest Upload(Feed feed, ContentHash archive, string requestedBy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(feed);
        ArgumentNullException.ThrowIfNull(archive);
        return Create(feed.Id, StaticImportKind.Upload, archive, requestedBy, now);
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public static StaticImportRequest Rehydrate(
        StaticImportRequestId id, FeedId feedId, StaticImportKind kind, ContentHash? archive, string requestedBy, DateTimeOffset requestedAt) =>
        new(id, feedId, kind, archive, requestedBy, requestedAt);

    private static StaticImportRequest Create(
        FeedId feedId, StaticImportKind kind, ContentHash? archive, string requestedBy, DateTimeOffset now)
    {
        if (feedId.Equals(default(FeedId))) throw new DomainException("Assign the import request to a persisted feed.");
        if (string.IsNullOrWhiteSpace(requestedBy)) throw new DomainException("Record who requested the import.");
        return new StaticImportRequest(default, feedId, kind, archive, requestedBy, now);
    }
}
