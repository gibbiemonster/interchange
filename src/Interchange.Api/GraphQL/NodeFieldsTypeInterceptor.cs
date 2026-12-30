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

using HotChocolate.Configuration;
using HotChocolate.CostAnalysis.Types;
using HotChocolate.Internal;
using HotChocolate.Types.Descriptors.Configurations;

namespace Interchange.Api.GraphQL;

internal sealed class NodeFieldsTypeInterceptor : TypeInterceptor
{
    public const int MaxNodes = 50;

    private const string IdDescription = "Get the globally unique ID. See Node.id for the format.";

    private const string EphemeralIdDescription = IdDescription + " Get it from realtime data, so it can change between polls.";

    public override void OnBeforeCompleteType(ITypeCompletionContext completionContext, TypeSystemConfiguration configuration)
    {
        switch (configuration)
        {
            case ObjectTypeConfiguration { Name: "Query" } query:
                DescribeQueryFields(query, completionContext);
                break;
            case InterfaceTypeConfiguration { Name: "Node" } node:
                node.Description = "Read an object that can be fetched again by its ID with `node` or `nodes`.";
                Field(node.Fields, "id").Description = NodeIds.FormatDescription;
                break;
            case ObjectTypeConfiguration type when type.Fields.FirstOrDefault(f => f.Name == "id") is { Description: null } id:
                id.Description = type.Name is NodeIds.Vehicle or NodeIds.Alert ? EphemeralIdDescription : IdDescription;
                break;
        }
    }

    private static void DescribeQueryFields(ObjectTypeConfiguration query, ITypeCompletionContext context)
    {
        var node = Field(query.Fields, "node");
        node.Description = "Get the object with this ID, or null if none. A malformed ID fails with INVALID_ID.";
        node.Arguments.Single().Description = "Specify the ID of the object, in the format described on Node.id.";

        var nodes = Field(query.Fields, "nodes");
        nodes.Description = $"List the objects with these IDs, in the same order. Null entries stand for IDs that match nothing. Pass at most {MaxNodes} IDs.";
        nodes.Arguments.Single().Description = $"Specify the IDs of the objects, at most {MaxNodes}.";
        nodes.AddDirective(new ListSizeDirective(MaxNodes, null, null, false, null), context.DescriptorContext.TypeInspector);
    }

    private static T Field<T>(IEnumerable<T> fields, string name) where T : FieldConfiguration =>
        fields.Single(f => f.Name == name);
}
