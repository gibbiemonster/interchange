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

using HotChocolate.Execution.Relay;

namespace Interchange.Api.GraphQL;

internal sealed class InterchangeNodeIdSerializer : INodeIdSerializer
{
    public string Format(string typeName, object internalId) =>
        internalId is string id ? NodeIds.Format(typeName, id) : throw new NodeIdInvalidFormatException(internalId);

    public NodeId Parse(string formattedId, INodeIdRuntimeTypeLookup runtimeTypeLookup) => Parse(formattedId);

    public NodeId Parse(string formattedId, Type runtimeType) => Parse(formattedId);

    private static NodeId Parse(string formattedId) =>
        NodeIds.TryParse(formattedId, out var typeName, out var internalId)
            ? new NodeId(typeName, internalId)
            : throw ApiErrors.InvalidId(formattedId);
}
