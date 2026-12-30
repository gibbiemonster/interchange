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

namespace Interchange.Ingest.StaticRefresh;

internal sealed class RefreshHolds
{
    private readonly Dictionary<FeedId, Hold> _holds = [];

    public readonly record struct Hold(DateTimeOffset Until, int Failures);

    public DateTimeOffset DueAfter(FeedId feed, DateTimeOffset due) =>
        _holds.TryGetValue(feed, out var hold) && hold.Until > due ? hold.Until : due;

    public void OnBusy(FeedId feed, DateTimeOffset retryAt) =>
        _holds[feed] = new Hold(retryAt, _holds.GetValueOrDefault(feed).Failures);

    public void OnSettled(FeedId feed) => _holds.Remove(feed);

    public Hold OnCrash(FeedId feed, RefreshPolicy policy, DateTimeOffset now)
    {
        var failures = _holds.GetValueOrDefault(feed).Failures + 1;
        var until = StaticRefreshSchedule.NextDue(feed, policy, now, StaticFetchOutcome.FetchFailed, failures, now) ?? now;
        return _holds[feed] = new Hold(until, failures);
    }

    public void RetainOnly(IReadOnlyCollection<FeedId> feeds)
    {
        foreach (var gone in _holds.Keys.Where(id => !feeds.Contains(id)).ToArray()) _holds.Remove(gone);
    }
}
