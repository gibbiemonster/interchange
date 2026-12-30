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

namespace Interchange.Domain.Registry;

public sealed class Org : AggregateRoot<OrgId>
{
    public string Slug { get; }
    public string Name { get; private set; }
    public string? Region { get; private set; }
    public string? Website { get; private set; }
    public string? Attribution { get; private set; }

    private Org(OrgId id, string slug, string name, string? region, string? website, string? attribution) : base(id)
    {
        Slug = slug;
        Name = name;
        Region = region;
        Website = website;
        Attribution = attribution;
    }

    public static Org Create(string slug, string name, string? region = null, string? website = null, string? attribution = null) =>
        new(default, RequireSlug(slug), RequireName(name), Blank(region), Blank(website), Blank(attribution));

    [EditorBrowsable(EditorBrowsableState.Never)]
    public static Org Rehydrate(OrgId id, string slug, string name, string? region, string? website, string? attribution) =>
        new(id, RequireSlug(slug), RequireStoredName(name), region, website, attribution);

    public void Rename(string name) => Name = RequireName(name);

    public void ChangeDetails(string? region, string? website, string? attribution)
    {
        Region = Blank(region);
        Website = Blank(website);
        Attribution = Blank(attribution);
    }

    private static string RequireSlug(string slug) =>
        SlugRules.IsValid(slug) ? slug : throw new DomainException(SlugRules.InvalidReason("Org", slug));

    private static string RequireName(string name) => RequireStoredName(name).Trim();

    private static string RequireStoredName(string name) =>
        string.IsNullOrWhiteSpace(name) ? throw new DomainException("Provide an org name.") : name;

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
