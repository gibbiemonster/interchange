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

internal static class RouteResolverExtensions
{
    public static async Task<RouteModel?> RouteOrNullAsync(this IResolverContext context, FeedSlug feed, string? routeId, FeedVersionId? version = null)
    {
        if (routeId is null) return null;
        var row = (version is { } own ? await context.DataLoader<RouteByVersionDataLoader>().LoadAsync(new VersionRef(own, routeId), context.RequestAborted) : null)
            ?? await context.DataLoader<RouteByRefDataLoader>().LoadAsync(new GtfsRef(feed, routeId), context.RequestAborted);
        return row is null ? null : new RouteModel(row, await context.QuirksAsync(feed));
    }

    public static async Task<RouteModel> RouteAsync(this IResolverContext context, FeedSlug feed, string routeId, FeedVersionId? version) =>
        await context.RouteOrNullAsync(feed, routeId, version) ?? throw ApiErrors.DataInconsistent(context, $"route '{routeId}' of feed '{feed}'");
}
