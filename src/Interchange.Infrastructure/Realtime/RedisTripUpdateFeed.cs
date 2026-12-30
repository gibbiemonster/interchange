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

using System.IO.Compression;
using StackExchange.Redis;
using Interchange.Application.Realtime;
using Interchange.Infrastructure.Redis;

namespace Interchange.Infrastructure.Realtime;

internal sealed class RedisTripUpdateFeed(IConnectionMultiplexer redis) : ITripUpdateFeed
{
    public async Task<byte[]?> GetGzippedAsync(RealtimeGeneration generation, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(generation);
        ct.ThrowIfCancellationRequested();
        return await redis.GetDatabase().StringGetAsync(RedisKeys.TripUpdates(generation.Feed, generation.Number));
    }

    internal static byte[] Gzip(byte[] body)
    {
        using var buffer = new MemoryStream(body.Length / 4);
        using (var gzip = new GZipStream(buffer, CompressionLevel.Optimal, leaveOpen: true)) gzip.Write(body);
        return buffer.ToArray();
    }
}
