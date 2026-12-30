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

using System.Buffers;
using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;
using StackExchange.Redis;

namespace Interchange.Infrastructure.Realtime.Redis;

/// <summary>
/// A realtime document as Redis keeps it: JSON, compressed when that's worth it. A trip repeats the same names for every stop, so it
/// shrinks about twelvefold, and trips are nearly all there is in Redis.
/// </summary>
internal static class PackedDoc
{
    /// <summary>Starts a compressed document. JSON can't start with it, so both can be read.</summary>
    private const byte Marker = 0x01;

    private const int HeaderLength = 1 + sizeof(int);

    private const int WorthIt = 256;

    /// <summary>Higher levels take twice as long to save a few more percent.</summary>
    private const int Quality = 2;

    private const int WindowBits = 18;

    private const int MaxLength = 16 * 1024 * 1024;

    public static RedisValue Pack<T>(T doc)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(doc, RealtimeJson.Options);
        if (json.Length < WorthIt) return json;

        var buffer = ArrayPool<byte>.Shared.Rent(HeaderLength + BrotliEncoder.GetMaxCompressedLength(json.Length));
        try
        {
            if (!BrotliEncoder.TryCompress(json, buffer.AsSpan(HeaderLength), out var written, Quality, WindowBits) || HeaderLength + written >= json.Length)
                return json;
            buffer[0] = Marker;
            BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(1), json.Length);
            return buffer.AsSpan(0, HeaderLength + written).ToArray();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    public static T Unpack<T>(RedisValue value)
    {
        ReadOnlyMemory<byte> bytes = value;
        var packed = bytes.Span;
        if (packed.Length < HeaderLength || packed[0] != Marker) return Parse<T>(packed);

        var length = BinaryPrimitives.ReadInt32LittleEndian(packed[1..]);
        if (length is <= 0 or > MaxLength) throw new JsonException($"Check the packed {typeof(T).Name} document; it claims to be {length} bytes.");
        var buffer = ArrayPool<byte>.Shared.Rent(length);
        try
        {
            if (!BrotliDecoder.TryDecompress(packed[HeaderLength..], buffer.AsSpan(0, length), out var written) || written != length)
                throw new JsonException($"Check the packed {typeof(T).Name} document; it is damaged.");
            return Parse<T>(buffer.AsSpan(0, length));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static T Parse<T>(ReadOnlySpan<byte> json) =>
        JsonSerializer.Deserialize<T>(json, RealtimeJson.Options) ?? throw new JsonException($"Check that the {typeof(T).Name} document is not null.");
}
