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

using Interchange.Domain.Realtime;

namespace Interchange.Api.GraphQL;

internal sealed class FeedType : ObjectType<FeedModel>
{
    protected override void Configure(IObjectTypeDescriptor<FeedModel> d)
    {
        d.Name("Feed");
        d.Description("Get a published GTFS schedule and its realtime data from one organization.");
        d.BindFieldsExplicitly();
        d.ImplementsNode().IdField(m => m.InternalId).ResolveNode(async (ctx, id) =>
            id is string slug && Domain.Registry.FeedSlug.TryCreate(slug, out var feed) ? await ctx.FeedOrNullAsync(feed) : null);
        d.Field(m => m.Slug).Description("Get the short unique name of the feed, used in IDs, e.g. \"nyct\".").Type<NonNullType<StringType>>();
        d.Field(m => m.Name).Description("Get the display name of the feed.").Type<NonNullType<StringType>>();
        d.Field("org").Description("Get the organization that publishes the feed.").Type<NonNullType<OrgType>>().Resolve(async ctx =>
        {
            var row = ctx.Parent<FeedModel>().Row;
            var org = await ctx.DataLoader<OrgDataLoader>().LoadAsync(row.OrgId, ctx.RequestAborted);
            return org is null ? throw ApiErrors.DataInconsistent(ctx, $"org '{row.OrgSlug}'") : new OrgModel(org);
        });
        d.Field(m => m.Timezone)
            .Description("Get the IANA time zone of the active schedule, e.g. \"America/New_York\", or null if no schedule is active. Without a usable zone, times fall back to UTC.")
            .Type<StringType>();
        d.Field(m => m.ActiveVersion).Description("Get the schedule version in use, or null before the first import.").Type<FeedVersionType>();
        d.Field("realtimeStatus").Description("Get the health of the feed's realtime data.").Type<NonNullType<RealtimeStatusType>>().Resolve(async ctx =>
            (await ctx.DataLoader<FeedStatusDataLoader>().LoadAsync(ctx.Parent<FeedModel>().Row.Slug, ctx.RequestAborted))?.Status ?? RealtimeStatus.None);
        d.Field("lastRealtimeAt").Description("Get when realtime data was last received, or null if never.").Type<DateTimeType>().Resolve(async ctx =>
        {
            var feed = ctx.Parent<FeedModel>();
            var status = await ctx.DataLoader<FeedStatusDataLoader>().LoadAsync(feed.Row.Slug, ctx.RequestAborted);
            return FeedTime.Local(status?.LastRealtimeAt, feed.Zone);
        });
    }
}
