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

namespace Interchange.Ingest;

internal sealed class FeedFilter
{
    private readonly HashSet<string>? _slugs;

    private FeedFilter(HashSet<string>? slugs) => _slugs = slugs;

    public static FeedFilter From(IReadOnlyCollection<string> feeds) =>
        new(feeds.Count == 0 ? null : new HashSet<string>(feeds, StringComparer.Ordinal));

    public bool Includes(FeedSlug feed) => _slugs is null || _slugs.Contains(feed.Value);
}
