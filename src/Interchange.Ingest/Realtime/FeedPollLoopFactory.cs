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

using Microsoft.Extensions.Options;
using Interchange.Application.Realtime;
using Interchange.Application.Registry;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;

namespace Interchange.Ingest.Realtime;

internal sealed class FeedPollLoopFactory(
    IServiceScopeFactory scopes,
    IFeedLease leases,
    TimetableWarmUp warmUp,
    RealtimeIngestMetrics metrics,
    IOptions<RealtimeIngestOptions> options,
    TimeProvider clock,
    ILogger<FeedPollLoop> logger)
{
    public FeedPollLoop Start(FeedSlug feed, IReadOnlyList<RealtimeSourceSummary> sources, IReadOnlySet<FeedVersionId> versionsInPlay)
    {
        var loop = new FeedPollLoop(feed, sources, versionsInPlay, scopes, leases, warmUp, metrics, options.Value, clock, logger);
        loop.Start();
        return loop;
    }
}
