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

namespace Interchange.Api.GraphQL;

internal static class AlertResolverExtensions
{
    public static async Task<IReadOnlyList<AlertModel>> AlertModelsAsync(this IResolverContext context, AlertTarget target)
    {
        var alerts = await context.DataLoader<AlertsDataLoader>().LoadAsync(target, context.RequestAborted) ?? [];
        if (alerts.Length == 0) return [];
        var zone = await context.ZoneAsync(target.Feed);
        return [.. alerts.Select(a => new AlertModel(target.Feed, a, zone))];
    }
}
