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
using Interchange.Domain.SharedKernel;

namespace Interchange.Domain.Schedule;

public enum StaticFetchOutcome
{
    Imported,

    Unchanged,

    NotModified,

    FetchFailed,

    ImportFailed,
}

internal static class StaticFetchOutcomes
{
    public static bool IsFailure(this StaticFetchOutcome outcome) => outcome is StaticFetchOutcome.FetchFailed or StaticFetchOutcome.ImportFailed;
}

public sealed record StaticFetchState(
    FeedId FeedId,
    string? ETag,
    string? LastModified,
    DateTimeOffset LastCheckedAt,
    DateTimeOffset? LastChangedAt,
    StaticFetchOutcome LastOutcome,
    int ConsecutiveFailures,
    string? LastError)
{
    public static StaticFetchState Succeeded(
        FeedId feedId, StaticFetchState? previous, StaticFetchOutcome outcome, string? etag, string? lastModified, DateTimeOffset now)
    {
        if (outcome.IsFailure()) throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Pass a successful outcome.");
        RequireSameFeed(feedId, previous);
        var notModified = outcome == StaticFetchOutcome.NotModified;
        return new StaticFetchState(
            feedId,
            notModified ? etag ?? previous?.ETag : etag,
            notModified ? lastModified ?? previous?.LastModified : lastModified,
            now,
            outcome == StaticFetchOutcome.Imported ? now : previous?.LastChangedAt,
            outcome,
            0,
            null);
    }

    public static StaticFetchState Failed(FeedId feedId, StaticFetchState? previous, StaticFetchOutcome outcome, string error, DateTimeOffset now)
    {
        if (!outcome.IsFailure()) throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Pass a failure outcome.");
        RequireSameFeed(feedId, previous);
        return new StaticFetchState(
            feedId,
            previous?.ETag,
            previous?.LastModified,
            now,
            previous?.LastChangedAt,
            outcome,
            (previous?.ConsecutiveFailures ?? 0) + 1,
            string.IsNullOrWhiteSpace(error) ? "unknown error" : error);
    }

    private static void RequireSameFeed(FeedId feedId, StaticFetchState? previous)
    {
        if (previous is not null && previous.FeedId != feedId)
            throw new DomainException($"Keep fetch state within one feed: the previous state belongs to feed {previous.FeedId}, got {feedId}.");
    }
}
