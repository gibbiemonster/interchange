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

using Interchange.Domain.Access;

namespace Interchange.Application.Access;

public sealed class ApiClientCommands(IUnitOfWork unitOfWork, IApiClientRepository clients)
{
    public async Task<string> IssueAsync(string name, CancellationToken ct)
    {
        var (client, key) = ApiClient.Issue(name);
        await clients.AddAsync(client, ct);
        return key;
    }

    public async Task SetEnabledAsync(ApiClientId id, bool enabled, CancellationToken ct)
    {
        await using var scope = await unitOfWork.BeginAsync(ct);
        var client = await clients.GetAsync(id, ct) ?? throw new NotFoundException($"Check that API client {id} exists.");
        if (enabled) client.Enable();
        else client.Disable();
        await clients.SaveAsync(client, ct);
        await scope.CommitAsync(ct);
    }

    public Task DeleteAsync(ApiClientId id, CancellationToken ct) => clients.DeleteAsync(id, ct);
}
