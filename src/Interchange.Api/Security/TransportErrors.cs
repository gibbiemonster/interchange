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

namespace Interchange.Api.Security;

internal static class TransportErrors
{
    public const string UnauthenticatedCode = "UNAUTHENTICATED";
    public const string RateLimitedCode = "RATE_LIMITED";

    public static readonly byte[] Unauthenticated = Body("Provide a valid API key.", UnauthenticatedCode);

    public static readonly byte[] RateLimited = Body("Slow down. Retry after the number of seconds in the Retry-After header.", RateLimitedCode);

    public static async ValueTask WriteAsync(HttpResponse response, int status, byte[] body, CancellationToken ct)
    {
        response.StatusCode = status;
        response.ContentType = "application/json";
        await response.Body.WriteAsync(body, ct);
    }

    private static byte[] Body(string message, string code) =>
        JsonSerializer.SerializeToUtf8Bytes(new { errors = new[] { new { message, extensions = new { code } } } });
}
