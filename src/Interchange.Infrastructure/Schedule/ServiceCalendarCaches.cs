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

using System.Text.Json;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using Interchange.Application;
using Interchange.Application.Schedule;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Timetable;
using Interchange.Infrastructure.Redis;

namespace Interchange.Infrastructure.Schedule;

internal sealed class RedisServiceCalendarCache(
    IConnectionMultiplexer redis, NpgsqlServiceCalendarReader reader, ILogger<RedisServiceCalendarCache> logger) : IServiceCalendarCache
{
    public async Task<IReadOnlySet<string>> GetActiveServiceIdsAsync(FeedSlug feed, FeedVersionId versionId, DateOnly date, CancellationToken ct)
    {
        var key = RedisKeys.ServiceIds(feed, versionId.Value, date);
        IDatabase? db = null;
        try
        {
            db = redis.GetDatabase();
            var cached = await db.StringGetAsync(key).WaitAsync(ct);
            if (cached.HasValue && TryParse(cached!, out var hit)) return hit;
        }
        catch (Exception ex) when (IsRedisFailure(ex))
        {
            logger.LogWarning(ex, "Compute the service calendar uncached for {Key}; the cache read failed.", key);
            db = null;
        }

        var ids = (await reader.GetServiceCalendarAsync(versionId, ct)).ActiveServiceIds(date);
        if (db is not null)
        {
            try
            {
                var json = JsonSerializer.Serialize(ids.Order(StringComparer.Ordinal));
                await db.StringSetAsync(key, json, RedisKeys.ServiceIdsTtl).WaitAsync(ct);
            }
            catch (Exception ex) when (IsRedisFailure(ex))
            {
                logger.LogWarning(ex, "Check the service calendar cache write for {Key}.", key);
            }
        }
        return ids;
    }

    private static bool IsRedisFailure(Exception ex) => ex is RedisException or TimeoutException;

    private static bool TryParse(string json, out IReadOnlySet<string> ids)
    {
        try
        {
            ids = new HashSet<string>(JsonSerializer.Deserialize<string[]>(json) ?? [], StringComparer.Ordinal);
            return true;
        }
        catch (JsonException)
        {
            ids = null!;
            return false;
        }
    }
}

internal sealed class InMemoryServiceCalendarCache(NpgsqlServiceCalendarReader reader) : IServiceCalendarCache
{
    private const int MaxVersions = 32;

    private readonly AsyncMemo<FeedVersionId, ServiceCalendar> _calendars = new(capacity: MaxVersions);

    public async Task<IReadOnlySet<string>> GetActiveServiceIdsAsync(FeedSlug feed, FeedVersionId versionId, DateOnly date, CancellationToken ct)
    {
        var calendar = await _calendars.GetOrLoadAsync(versionId, id => reader.GetServiceCalendarAsync(id, CancellationToken.None), ct);
        return calendar.ActiveServiceIds(date);
    }
}
