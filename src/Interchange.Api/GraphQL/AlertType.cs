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

namespace Interchange.Api.GraphQL;

internal sealed class AlertType : ObjectType<AlertModel>
{
    protected override void Configure(IObjectTypeDescriptor<AlertModel> d)
    {
        d.Name("Alert");
        d.Description("Get a service alert from realtime feed data, such as a detour or an elevator outage.");
        d.BindFieldsExplicitly();
        d.ImplementsNode().IdField(m => m.InternalId).ResolveNode(async (ctx, id) =>
        {
            if (!NodeIds.TrySplit(id, out var feed, out var local)) return null;
            var alert = (await ctx.Service<AlertQueryHandler>().GetByIdAsync(feed, [local], ctx.RequestAborted)).FirstOrDefault();
            return alert is null ? null : new AlertModel(feed, alert, await ctx.ZoneAsync(feed));
        });
        d.Field("feed").Description("Get the feed that published the alert.").Type<NonNullType<FeedType>>()
            .Resolve(async ctx => await ctx.FeedAsync(ctx.Parent<AlertModel>().Feed));
        d.Field(m => m.Cause).Description("Get why the alert was issued.").Type<NonNullType<AlertCauseType>>();
        d.Field(m => m.Effect).Description("Get what the alert means for riders.").Type<NonNullType<AlertEffectType>>();
        d.Field(m => m.Severity).Description("Get how serious the alert is.").Type<NonNullType<AlertSeverityType>>();
        d.Field("header").Description("Get the headline in the requested language, or null if none.").Language()
            .Resolve(ctx => ctx.Parent<AlertModel>().Alert.HeaderText?.Best(ctx.ArgumentValue<string?>("language")));
        d.Field("description").Description("Get the full text in the requested language, or null if none.").Language()
            .Resolve(ctx => ctx.Parent<AlertModel>().Alert.DescriptionText?.Best(ctx.ArgumentValue<string?>("language")));
        d.Field("url").Description("Get the link to more information in the requested language, or null if none.").Language()
            .Resolve(ctx => ctx.Parent<AlertModel>().Alert.Url?.Best(ctx.ArgumentValue<string?>("language")));
        d.Field(m => m.HeaderTranslations).Description("Get the headline in every language.")
            .Type<NonNullType<ListType<NonNullType<TranslationType>>>>();
        d.Field(m => m.DescriptionTranslations).Description("Get the full text in every language.")
            .Type<NonNullType<ListType<NonNullType<TranslationType>>>>();
        d.Field(m => m.ActivePeriods).Description("Get when the alert applies. An empty list means it applies for as long as it is published.")
            .Type<NonNullType<ListType<NonNullType<TimeRangeType>>>>();
        d.Field(m => m.InformedEntities).Description("Get the routes, stops and trips the alert affects.")
            .Type<NonNullType<ListType<NonNullType<InformedEntityType>>>>();
    }
}
