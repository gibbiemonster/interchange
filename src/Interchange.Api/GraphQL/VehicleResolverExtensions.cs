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
using Interchange.Domain.Registry;

namespace Interchange.Api.GraphQL;

internal static class VehicleResolverExtensions
{
    public static async Task<VehicleModel?> VehicleAsync(this IResolverContext context, FeedSlug feed, string? vehicleKey)
    {
        if (string.IsNullOrEmpty(vehicleKey)) return null;
        var view = await context.DataLoader<VehicleDataLoader>().LoadAsync(new VehicleRef(feed, vehicleKey), context.RequestAborted);
        return view is null ? null : new VehicleModel(view, await context.ZoneAsync(feed));
    }
}
