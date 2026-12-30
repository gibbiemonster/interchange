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

using System.ComponentModel;
using Interchange.Domain.SharedKernel;

namespace Interchange.Domain.Access;

public sealed class ApiClient : AggregateRoot<ApiClientId>
{
    public string Name { get; }
    public string KeyHash { get; }
    public bool Enabled { get; private set; }

    private ApiClient(ApiClientId id, string name, string keyHash, bool enabled) : base(id)
    {
        Name = name;
        KeyHash = keyHash;
        Enabled = enabled;
    }

    public static (ApiClient Client, string Key) Issue(string name)
    {
        var clientName = RequireName(name).Trim();
        var key = ApiKey.Generate();
        return (new ApiClient(default, clientName, ApiKey.Hash(key), enabled: true), key);
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public static ApiClient Rehydrate(ApiClientId id, string name, string keyHash, bool enabled) =>
        new(id, RequireName(name), keyHash, enabled);

    public void Enable() => Enabled = true;

    public void Disable() => Enabled = false;

    private static string RequireName(string name) =>
        string.IsNullOrWhiteSpace(name) ? throw new DomainException("Provide an API client name.") : name;
}
