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

using Interchange.Domain.SharedKernel;

namespace Interchange.Domain.Schedule;

public sealed record ContentHash
{
    public string Value { get; }

    private ContentHash(string value) => Value = value;

    public static ContentHash Parse(string hex)
    {
        if (hex is null || hex.Length != 64 || !hex.All(Uri.IsHexDigit))
            throw new DomainException($"Use a sha256 content hash of 64 hex characters, got '{hex}'.");
        return new ContentHash(hex.ToLowerInvariant());
    }

    public static ContentHash FromDigest(ReadOnlySpan<byte> sha256Digest)
    {
        if (sha256Digest.Length != 32) throw new DomainException($"Use a sha256 digest of 32 bytes, got {sha256Digest.Length}.");
        return new ContentHash(Convert.ToHexStringLower(sha256Digest));
    }

    public override string ToString() => Value;
}
