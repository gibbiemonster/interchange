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

using Interchange.Application.Query;
using Interchange.Application.Registry;

namespace Interchange.Api.GraphQL;

internal sealed class OrgType : ObjectType<OrgModel>
{
    protected override void Configure(IObjectTypeDescriptor<OrgModel> d)
    {
        d.Name("Org");
        d.Description("Read an organization that publishes one or more feeds, usually a transit agency.");
        d.BindFieldsExplicitly();
        d.ImplementsNode().IdField(m => m.InternalId).ResolveNode(async (ctx, id) =>
            id is string slug
                ? (await ctx.Service<IFeedCatalog>().ListOrgsAsync(ctx.RequestAborted)).Where(o => o.Slug == slug).Select(o => new OrgModel(o)).FirstOrDefault()
                : null);
        d.Field(m => m.Slug).Description("Get the short unique name of the organization, used in its ID.").Type<NonNullType<StringType>>();
        d.Field(m => m.Name).Description("Get the display name of the organization.").Type<NonNullType<StringType>>();
        d.Field(m => m.Region).Description("Get the area the organization serves, e.g. \"New York City\". Null when not set.").Type<StringType>();
        d.Field(m => m.Website).Description("Get the organization's website. Null when not set.").Type<StringType>();
        d.Field(m => m.Attribution).Description("Get the credit line to show with the organization's data. Null when not required.").Type<StringType>();
        d.Field("feeds").Description("List the feeds the organization publishes.").Type<NonNullType<ListType<NonNullType<FeedType>>>>().Resolve(async ctx =>
        {
            var org = ctx.Parent<OrgModel>().Row.OrgId;
            return await ctx.FeedModelsAsync((await ctx.Service<FeedDirectory>().ListAsync(ctx.RequestAborted)).Where(f => f.OrgId == org));
        });
    }
}
