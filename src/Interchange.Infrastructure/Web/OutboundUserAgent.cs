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

using Microsoft.Extensions.Configuration;

namespace Interchange.Infrastructure.Web;


internal static class OutboundUserAgent
{
    public const string Setting = "Interchange:HttpClient:UserAgent";

    public static void Apply(HttpClient client, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(configuration);

        var value = configuration[Setting]?.Trim();
        if (string.IsNullOrEmpty(value)) return;

        client.DefaultRequestHeaders.UserAgent.Clear();
        if (!client.DefaultRequestHeaders.UserAgent.TryParseAdd(value))
            throw new InvalidOperationException($"Invalid User-Agent config");
    }
}
