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

using HotChocolate.Execution;
using HotChocolate.Execution.Configuration;
using HotChocolate.Language;

namespace Interchange.Api.GraphQL;

internal static class IntrospectionCost
{
    private const string Key = "Interchange.IntrospectionCost";

    public const int MaxSchemaSelections = 1;

    public const int MaxTypeSelections = 10;

    public static IRequestExecutorBuilder SkipCostAnalysisForIntrospection(this IRequestExecutorBuilder builder) =>
        builder.UseRequest(
            next => context =>
            {
                if (IsIntrospectionOnly(context.OperationDocumentInfo.Document, context.Request.OperationName))
                {
                    var options = context.GetCostOptions();
                    context.SetCostOptions(new HotChocolate.CostAnalysis.RequestCostOptions(
                        options.MaxFieldCost, options.MaxTypeCost, options.EnforceCostLimits, skipAnalyzer: true, options.MaxResponseSize));
                }
                return next(context);
            },
            key: Key,
            before: WellKnownRequestMiddleware.CostAnalyzerMiddleware);

    public static bool IsIntrospectionOnly(DocumentNode? document, string? operationName)
    {
        if (document is null) return false;
        var operations = document.Definitions.OfType<OperationDefinitionNode>().ToList();
        var operation = operationName is null
            ? operations.Count == 1 ? operations[0] : null
            : operations.FirstOrDefault(o => o.Name?.Value == operationName);
        if (operation is not { Operation: OperationType.Query }) return false;
        var fragments = document.Definitions.OfType<FragmentDefinitionNode>().ToDictionary(f => f.Name.Value, StringComparer.Ordinal);
        var counts = new Counts();
        return OnlyIntrospection(operation.SelectionSet, fragments, [], counts)
            && counts.Schema <= MaxSchemaSelections
            && counts.Type <= MaxTypeSelections;
    }

    private sealed class Counts
    {
        public int Schema;
        public int Type;
    }

    private static bool OnlyIntrospection(
        SelectionSetNode selections, IReadOnlyDictionary<string, FragmentDefinitionNode> fragments, HashSet<string> visiting, Counts counts)
    {
        foreach (var selection in selections.Selections)
        {
            switch (selection)
            {
                case FieldNode { Name.Value: "__schema" }:
                    counts.Schema++;
                    continue;
                case FieldNode { Name.Value: "__type" }:
                    counts.Type++;
                    continue;
                case FieldNode { Name.Value: "__typename" }:
                    continue;
                case InlineFragmentNode inline when OnlyIntrospection(inline.SelectionSet, fragments, visiting, counts):
                    continue;
                case FragmentSpreadNode spread
                    when fragments.TryGetValue(spread.Name.Value, out var fragment) && visiting.Add(spread.Name.Value):
                    var only = OnlyIntrospection(fragment.SelectionSet, fragments, visiting, counts);
                    visiting.Remove(spread.Name.Value);
                    if (only) continue;
                    return false;
                default:
                    return false;
            }
        }
        return true;
    }
}
