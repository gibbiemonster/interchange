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
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;

namespace Interchange.Api.GraphQL;

internal static class StopResolverExtensions
{
    public static async Task<StopModel?> StopOrNullAsync(this IResolverContext context, FeedSlug feed, string stopId, FeedVersionId? version = null)
    {
        var row = (version is { } own ? await context.DataLoader<StopByVersionDataLoader>().LoadAsync(new VersionRef(own, stopId), context.RequestAborted) : null)
            ?? await context.DataLoader<StopByRefDataLoader>().LoadAsync(new GtfsRef(feed, stopId), context.RequestAborted);
        return row is null ? null : new StopModel(row);
    }

    public static async Task<StopModel> StopAsync(this IResolverContext context, FeedSlug feed, string stopId, FeedVersionId? version) =>
        await context.StopOrNullAsync(feed, stopId, version) ?? throw ApiErrors.DataInconsistent(context, $"stop '{stopId}' of feed '{feed}'");
}
