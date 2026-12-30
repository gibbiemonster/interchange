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
using Interchange.Domain.Schedule;

namespace Interchange.Application.Schedule;

public interface IFeedVersionRepository
{
    Task<FeedVersion?> GetAsync(FeedVersionId id, CancellationToken ct);

    Task<IReadOnlyList<FeedVersion>> FindBySha256Async(FeedId feedId, ContentHash hash, CancellationToken ct);

    Task<IReadOnlyList<FeedVersion>> ListByFeedAsync(FeedId feedId, CancellationToken ct);

    Task<IReadOnlyList<FeedVersion>> FindLoadingAsync(FeedId feedId, CancellationToken ct);

    Task AddAsync(FeedVersion version, CancellationToken ct);

    Task SaveAsync(FeedVersion version, CancellationToken ct);
}
