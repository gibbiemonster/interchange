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

public sealed class FeedVersion : AggregateRoot<FeedVersionId>
{
    public FeedId FeedId { get; }
    public ContentHash ContentHash { get; }
    public ImportSource Source { get; }
    public string? SourceUrl { get; }
    public DateTimeOffset FetchedAt { get; }

    public DateTimeOffset? ImportedAt { get; private set; }

    public DateTimeOffset? ActivatedAt { get; private set; }

    public FeedVersionStatus Status { get; private set; }
    public VersionMetadata? Metadata { get; private set; }
    public VersionStats? Stats { get; private set; }
    public string? Error { get; private set; }

    private FeedVersion(
        FeedVersionId id, FeedId feedId, ContentHash contentHash, ImportSource source, string? sourceUrl,
        DateTimeOffset fetchedAt, DateTimeOffset? importedAt, DateTimeOffset? activatedAt, FeedVersionStatus status,
        VersionMetadata? metadata, VersionStats? stats, string? error) : base(id)
    {
        FeedId = feedId;
        ContentHash = contentHash;
        Source = source;
        SourceUrl = sourceUrl;
        FetchedAt = fetchedAt;
        ImportedAt = importedAt;
        ActivatedAt = activatedAt;
        Status = status;
        Metadata = metadata;
        Stats = stats;
        Error = error;
    }

    public static FeedVersion Begin(FeedId feedId, ContentHash contentHash, ImportSource source, string? sourceUrl, DateTimeOffset now)
    {
        if (feedId.Equals(default(FeedId))) throw new DomainException("Assign the feed version to a persisted feed.");
        if (source == ImportSource.Url && string.IsNullOrWhiteSpace(sourceUrl))
            throw new DomainException("Record the URL the version was fetched from.");
        return new FeedVersion(default, feedId, contentHash, source, string.IsNullOrWhiteSpace(sourceUrl) ? null : sourceUrl,
            now, null, null, FeedVersionStatus.Loading, null, null, null);
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public static FeedVersion Rehydrate(
        FeedVersionId id, FeedId feedId, ContentHash contentHash, ImportSource source, string? sourceUrl,
        DateTimeOffset fetchedAt, DateTimeOffset? importedAt, DateTimeOffset? activatedAt, FeedVersionStatus status,
        VersionMetadata? metadata, VersionStats? stats, string? error) =>
        new(id, feedId, contentHash, source, sourceUrl, fetchedAt, importedAt, activatedAt, status, metadata, stats, error);

    public bool IsCurrentContent => Status is FeedVersionStatus.Ready or FeedVersionStatus.Active;

    public void CompleteImport(VersionMetadata metadata, VersionStats stats, DateTimeOffset now)
    {
        Require(FeedVersionStatus.Loading, "complete its import");
        if (metadata.Timezone is null)
            throw new DomainException("Set agency_timezone in agency.txt before completing the import.");
        Metadata = metadata;
        Stats = stats;
        ImportedAt = now;
        Status = FeedVersionStatus.Ready;
    }

    public void Fail(string reason, DateTimeOffset now)
    {
        Require(FeedVersionStatus.Loading, "fail");
        Error = string.IsNullOrWhiteSpace(reason) ? "unknown error" : reason;
        ImportedAt = now;
        Status = FeedVersionStatus.Failed;
    }

    public bool IsAbandoned(DateTimeOffset now, TimeSpan maxImportDuration) =>
        Status == FeedVersionStatus.Loading && now - FetchedAt > maxImportDuration;

    public void Abandon(DateTimeOffset now, TimeSpan maxImportDuration)
    {
        Require(FeedVersionStatus.Loading, "be abandoned");
        if (!IsAbandoned(now, maxImportDuration))
            throw new DomainException($"Wait until the import of feed version {Id} exceeds {maxImportDuration}; it began at {FetchedAt:O}.");
        Fail($"Abandon the import: it still loads {now - FetchedAt:c} after it began; the limit is {maxImportDuration:c}.", now);
    }

    internal void Activate(DateTimeOffset now)
    {
        if (Status is not (FeedVersionStatus.Ready or FeedVersionStatus.Superseded))
            throw IllegalTransition("activate", "Ready or Superseded");
        Status = FeedVersionStatus.Active;
        ActivatedAt = now;
    }

    internal void Supersede()
    {
        Require(FeedVersionStatus.Active, "be superseded");
        Status = FeedVersionStatus.Superseded;
    }

    public void Drop()
    {
        if (Status is not (FeedVersionStatus.Ready or FeedVersionStatus.Superseded or FeedVersionStatus.Failed))
            throw IllegalTransition("be dropped", "Ready, Superseded or Failed");
        Status = FeedVersionStatus.Dropped;
    }

    private void Require(FeedVersionStatus expected, string action)
    {
        if (Status != expected) throw IllegalTransition(action, expected.ToString());
    }

    private DomainException IllegalTransition(string action, string expected) =>
        new($"Check that feed version {Id} can {action}: its status is {Status}, expected {expected}.");
}
