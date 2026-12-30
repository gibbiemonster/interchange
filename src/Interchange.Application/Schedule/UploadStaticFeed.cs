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

using Microsoft.Extensions.Logging;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;

namespace Interchange.Application.Schedule;

public sealed record UploadStaticFeed(FeedId FeedId, ContentHash Archive);

public sealed class UploadStaticFeedHandler(
    IFeedImportLock locks,
    IContentStore contentStore,
    ImportStaticFeedHandler importer,
    ILogger<UploadStaticFeedHandler> logger)
{
    private static readonly IReadOnlyDictionary<string, long> NoRows = new Dictionary<string, long>();

    public async Task<ImportResult?> HandleAsync(UploadStaticFeed command, CancellationToken ct)
    {
        await using var held = await locks.TryAcquireAsync(command.FeedId, ct);
        if (held is null) return null;

        await using var stored = await contentStore.OpenAsync(command.Archive, ct);
        if (stored is null)
        {
            logger.LogError("Feed {FeedId}: check archive {Hash} in the content store; it is missing", command.FeedId, command.Archive);
            return new ImportResult(ImportOutcome.Failed, null, NoRows, 0, $"Check that archive {command.Archive} exists.");
        }
        return await importer.HandleAsync(new ImportStoredStaticFeed(command.FeedId, stored, ImportSource.Upload, SourceUrl: null), ct);
    }
}
