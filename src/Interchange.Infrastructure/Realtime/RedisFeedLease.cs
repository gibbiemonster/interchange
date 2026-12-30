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

using StackExchange.Redis;
using Interchange.Application.Realtime;
using Interchange.Domain.Registry;
using Interchange.Infrastructure.Redis;

namespace Interchange.Infrastructure.Realtime;

internal sealed class RedisFeedLease(IConnectionMultiplexer redis) : IFeedLease
{
    private static readonly LuaScript RenewScript = LuaScript.Prepare(
        "if redis.call('GET', @key) == @token then return redis.call('PEXPIRE', @key, @ttl) else return 0 end");

    private static readonly LuaScript ReleaseScript = LuaScript.Prepare(
        "if redis.call('GET', @key) == @token then return redis.call('DEL', @key) else return 0 end");

    public async Task<RealtimeLease?> TryAcquireAsync(FeedSlug feed, TimeSpan ttl, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(feed);
        EnsurePositive(ttl);
        ct.ThrowIfCancellationRequested();
        var token = $"{Environment.MachineName}:{Guid.NewGuid():N}";
        var acquired = await redis.GetDatabase().StringSetAsync(RedisKeys.RealtimeLease(feed), token, ttl, When.NotExists);
        return acquired ? new RealtimeLease(feed, token) : null;
    }

    public async Task<bool> RenewAsync(RealtimeLease lease, TimeSpan ttl, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(lease);
        EnsurePositive(ttl);
        ct.ThrowIfCancellationRequested();
        var result = await RenewScript.EvaluateAsync(redis.GetDatabase(), new
        {
            key = (RedisKey)RedisKeys.RealtimeLease(lease.Feed),
            token = (RedisValue)lease.Token,
            ttl = (RedisValue)(long)ttl.TotalMilliseconds,
        });
        return (long)result == 1;
    }

    public async Task ReleaseAsync(RealtimeLease lease, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(lease);
        ct.ThrowIfCancellationRequested();
        await ReleaseScript.EvaluateAsync(redis.GetDatabase(), new
        {
            key = (RedisKey)RedisKeys.RealtimeLease(lease.Feed),
            token = (RedisValue)lease.Token,
        });
    }

    private static void EnsurePositive(TimeSpan ttl)
    {
        if (ttl < TimeSpan.FromMilliseconds(1)) throw new ArgumentOutOfRangeException(nameof(ttl), ttl, "Set the lease TTL to at least 1 ms.");
    }
}
