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

using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using Interchange.Application.Realtime;
using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;
using Interchange.Infrastructure.Realtime.Redis;
using Interchange.Infrastructure.Redis;

namespace Interchange.Infrastructure.Realtime;

internal sealed class RedisRealtimePublisher(IConnectionMultiplexer redis, ILogger<RedisRealtimePublisher> logger) : IRealtimePublisher
{
    private static readonly LuaScript FlipScript = LuaScript.Prepare("""
        if redis.call('GET', @lease) ~= @token then return 0 end
        local current = tonumber(redis.call('GET', @gen) or '0')
        if current >= tonumber(@generation) then return -1 end
        redis.call('SET', @gen, @generation, 'EX', tonumber(@ttl))
        return 1
        """);

    private readonly ConcurrentDictionary<string, (long Generation, RedisKey[] Keys)> _lastWritten = new(StringComparer.Ordinal);

    public async Task<long> PublishGenerationAsync(ResolvedSnapshot snapshot, RealtimeLease lease, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(lease);
        if (lease.Feed != snapshot.Feed)
            throw new ArgumentException($"Use a lease for feed '{lease.Feed}' to publish feed '{snapshot.Feed}'.", nameof(lease));
        ct.ThrowIfCancellationRequested();

        var feed = snapshot.Feed;
        var db = redis.GetDatabase();
        var generation = await db.StringIncrementAsync(RedisKeys.GenerationSequence(feed));
        var ttl = RedisKeys.GenerationTtlFor(snapshot.Meta);
        var keys = await GenerationBatch.WriteAsync(db, snapshot, generation, ttl);
        ct.ThrowIfCancellationRequested();

        var result = (long)await FlipScript.EvaluateAsync(db, new
        {
            lease = (RedisKey)RedisKeys.RealtimeLease(feed),
            gen = (RedisKey)RedisKeys.Generation(feed),
            token = (RedisValue)lease.Token,
            generation = (RedisValue)generation,
            ttl = (RedisValue)(long)Math.Ceiling(ttl.TotalSeconds),
        });
        switch (result)
        {
            case 1:
                break;
            case 0:
                throw new LeaseLostException("Reacquire the lease; it was lost");
            default:
                throw new LeaseLostException("Skip this generation; a newer generation is live");
        }

        await RetirePreviousAsync(db, feed, generation, keys);
        return generation;
    }

    private async Task RetirePreviousAsync(IDatabase db, FeedSlug feed, long generation, RedisKey[] keys)
    {
        var previous = _lastWritten.TryGetValue(feed.Value, out var last) ? last : default;
        _lastWritten[feed.Value] = (generation, keys);
        if (previous.Keys is not { Length: > 0 } || previous.Generation >= generation) return;
        try
        {
            var batch = db.CreateBatch();
            var pending = previous.Keys.Select(k => batch.KeyExpireAsync(k, RedisKeys.RetiredGenerationTtl)).ToArray();
            batch.Execute();
            await Task.WhenAll(pending);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            logger.LogWarning(ex, "Check realtime generation {Generation} of feed {Feed}; it could not be retired", previous.Generation, feed);
        }
    }
}
