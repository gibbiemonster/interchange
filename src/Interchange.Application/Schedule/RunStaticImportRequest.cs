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
using Interchange.Domain.Schedule;

namespace Interchange.Application.Schedule;

public enum StaticImportRunOutcome
{
    Completed,

    Busy,
}

public sealed class RunStaticImportRequestHandler(
    IStaticImportQueue queue,
    RefreshStaticFeedHandler refresher,
    UploadStaticFeedHandler uploader,
    ILogger<RunStaticImportRequestHandler> logger)
{
    public async Task<StaticImportRunOutcome> HandleAsync(StaticImportRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var busy = request.Kind switch
        {
            StaticImportKind.Refresh => await RefreshAsync(request, ct),
            StaticImportKind.Upload => await UploadAsync(request, ct),
            _ => throw new ArgumentOutOfRangeException(nameof(request), request.Kind, null),
        };
        if (busy) return StaticImportRunOutcome.Busy;

        await queue.RemoveAsync(request.Id, CancellationToken.None);
        return StaticImportRunOutcome.Completed;
    }

    private async Task<bool> RefreshAsync(StaticImportRequest request, CancellationToken ct)
    {
        var result = await refresher.HandleAsync(RefreshStaticFeed.Forced(request.FeedId), ct);
        logger.LogInformation("Feed {FeedId}: record refresh requested by {Actor}; it finished {Outcome}", request.FeedId, request.RequestedBy, result.Outcome);
        return result.Outcome == StaticRefreshOutcome.Busy;
    }

    private async Task<bool> UploadAsync(StaticImportRequest request, CancellationToken ct)
    {
        var archive = request.Archive ?? throw new InvalidOperationException($"Attach an archive to upload request {request.Id}.");
        var result = await uploader.HandleAsync(new UploadStaticFeed(request.FeedId, archive), ct);
        if (result is null) return true;
        logger.LogInformation("Feed {FeedId}: record upload by {Actor}; it finished {Outcome} (version {Version})",
            request.FeedId, request.RequestedBy, result.Outcome, result.FeedVersionId);
        return false;
    }
}
