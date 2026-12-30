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

using HotChocolate.Resolvers;
using Interchange.Application.Query;
using Interchange.Application.Registry;
using Interchange.Domain.Quirks;
using Interchange.Domain.Registry;

namespace Interchange.Api.GraphQL;

internal static class FeedResolverExtensions
{
    public static async Task<TimeZoneInfo> ZoneAsync(this IResolverContext context, FeedSlug feed) =>
        FeedTime.ZoneOf(await context.Service<FeedDirectory>().GetAsync(feed, context.RequestAborted));

    public static async Task<FeedModel?> FeedOrNullAsync(this IResolverContext context, FeedSlug feed) =>
        await context.Service<FeedDirectory>().FindAsync(feed, context.RequestAborted) is { } row
            ? new FeedModel(row, await context.ZoneAsync(feed))
            : null;

    public static async Task<FeedModel> FeedAsync(this IResolverContext context, FeedSlug feed) =>
        await context.FeedOrNullAsync(feed) ?? throw ApiErrors.DataInconsistent(context, $"feed '{feed}'");

    public static async Task<List<FeedModel>> FeedModelsAsync(this IResolverContext context, IEnumerable<FeedSummaryRow> rows)
    {
        var feeds = new List<FeedModel>();
        foreach (var row in rows) feeds.Add(new FeedModel(row, await context.ZoneAsync(row.Slug)));
        return feeds;
    }

    public static async Task<FeedQuirks> QuirksAsync(this IResolverContext context, FeedSlug feed)
    {
        var feedContext = await context.Service<FeedDirectory>().GetAsync(feed, context.RequestAborted);
        return FeedQuirks.Resolve(context.Service<IEnumerable<FeedQuirks>>(), feedContext?.Feed.Quirks);
    }
}
