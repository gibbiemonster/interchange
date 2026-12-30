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

internal static class IdArgumentExtensions
{
    public static FeedScopedId IdArgument(this IResolverContext context, params string[] expectedTypes)
    {
        var id = context.ArgumentValue<string>("id");
        if (!NodeIds.TryParse(id, out var type, out var internalId)) throw ApiErrors.InvalidId(id);
        if (!expectedTypes.Contains(type)) throw ApiErrors.WrongIdType(id, type, expectedTypes);
        return NodeIds.TrySplit(internalId, out var feed, out var local) ? new FeedScopedId(type, feed, local) : throw ApiErrors.InvalidId(id);
    }
}
