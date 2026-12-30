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

namespace Interchange.Api.GraphQL;

internal static class TripResolverExtensions
{
    public static async Task<ScheduledTripModel?> ScheduledTripAsync(this IResolverContext context, FeedSlug feed, string tripId)
    {
        var feedContext = await context.Service<FeedDirectory>().GetAsync(feed, context.RequestAborted);
        if (feedContext?.Feed.ActiveVersionId is not { } active) return null;
        var row = await context.DataLoader<ScheduledTripByVersionDataLoader>().LoadAsync(new VersionRef(active, tripId), context.RequestAborted)
            ?? await context.DataLoader<RetainedScheduledTripDataLoader>().LoadAsync(new GtfsRef(feed, tripId), context.RequestAborted);
        return row is null ? null : new ScheduledTripModel(row);
    }

    public static async Task<TripModel?> TripAsync(this IResolverContext context, TripInstanceQuery query)
    {
        var view = await context.DataLoader<TripInstanceDataLoader>().LoadAsync(query, context.RequestAborted);
        return view is null ? null : TripModel.From(view, await context.ZoneAsync(query.Feed));
    }
}
