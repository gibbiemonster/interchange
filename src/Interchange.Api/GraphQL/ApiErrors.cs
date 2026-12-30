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

internal static class ApiErrors
{
    public const string InvalidIdCode = "INVALID_ID";
    public const string WrongIdTypeCode = "WRONG_ID_TYPE";
    public const string InvalidArgumentCode = "INVALID_ARGUMENT";
    public const string PlannerUnavailableCode = "PLANNER_UNAVAILABLE";
    public const string DataInconsistentCode = "DATA_INCONSISTENT";

    public static GraphQLException InvalidId(string? id) => Exception(InvalidIdCode, $"Use a valid ID instead of '{id}'.");

    public static GraphQLException WrongIdType(string id, string actualType, params string[] expectedTypes) =>
        Exception(WrongIdTypeCode, $"Use a {string.Join(" or ", expectedTypes)} ID instead of '{id}', which is a {actualType} ID.");

    public static GraphQLException InvalidArgument(string argument, string reason) =>
        new(ErrorBuilder.New().SetMessage($"Fix argument '{argument}': {reason}").SetCode(InvalidArgumentCode)
            .SetExtension("argument", argument).Build());

    public static GraphQLException PlannerUnavailable(string message) => Exception(PlannerUnavailableCode, message);

    public static GraphQLException DataInconsistent(IResolverContext context, string missing)
    {
        context.Service<ILoggerFactory>().CreateLogger(typeof(ApiErrors).FullName!)
            .LogWarning("Report field {Path} referencing {Missing}, absent from the schedule data.", context.Path.ToString(), missing);
        return Exception(DataInconsistentCode, $"Retry later; {missing} is missing from the schedule data for this field.");
    }

    private static GraphQLException Exception(string code, string message) =>
        new(ErrorBuilder.New().SetMessage(message).SetCode(code).Build());
}
