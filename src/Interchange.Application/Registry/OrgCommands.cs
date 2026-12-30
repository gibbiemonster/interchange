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

using Interchange.Domain.Registry;

namespace Interchange.Application.Registry;

public sealed record OrgDetails(string Name, string? Region, string? Website, string? Attribution);

public sealed class OrgCommands(IUnitOfWork unitOfWork, IOrgRepository orgs)
{
    public async Task<OrgId> CreateAsync(string slug, OrgDetails details, CancellationToken ct)
    {
        var org = Org.Create(slug, details.Name, details.Region, details.Website, details.Attribution);
        await orgs.AddAsync(org, ct);
        return org.Id;
    }

    public async Task UpdateAsync(OrgId id, OrgDetails details, CancellationToken ct)
    {
        await using var scope = await unitOfWork.BeginAsync(ct);
        var org = await orgs.GetAsync(id, ct) ?? throw new NotFoundException($"Check that org {id} exists.");
        org.Rename(details.Name);
        org.ChangeDetails(details.Region, details.Website, details.Attribution);
        await orgs.SaveAsync(org, ct);
        await scope.CommitAsync(ct);
    }
}
