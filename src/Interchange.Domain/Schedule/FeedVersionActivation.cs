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

public static class FeedVersionActivation
{
    public static void Activate(Feed feed, FeedVersion candidate, FeedVersion? currentActive, DateTimeOffset now)
    {
        if (!candidate.FeedId.Equals(feed.Id))
            throw new DomainException($"Check that version {candidate.Id} belongs to feed {candidate.FeedId}; expected feed {feed.Id} ('{feed.Slug}').");
        if (candidate.Status is not (FeedVersionStatus.Ready or FeedVersionStatus.Superseded))
            throw new DomainException($"Check that version {candidate.Id} has status Ready or Superseded; it has {candidate.Status}.");

        if (feed.ActiveVersionId is { } activeId)
        {
            if (currentActive is null || !currentActive.Id.Equals(activeId))
                throw new DomainException($"Pass the current version of feed '{feed.Slug}' as version {activeId}.");
            if (!currentActive.FeedId.Equals(feed.Id))
                throw new DomainException($"Check that version {currentActive.Id} belongs to feed '{feed.Slug}'.");
            currentActive.Supersede();
        }
        else if (currentActive is not null)
        {
            throw new DomainException($"Omit the current version for feed '{feed.Slug}'; it has no active version, but version {currentActive.Id} was supplied.");
        }

        candidate.Activate(now);
        feed.SetActiveVersion(candidate.Id, now);
    }
}
