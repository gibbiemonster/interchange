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

using Dapper;
using Interchange.Application.Schedule;
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Import;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Schedule;

internal sealed class ImportIssueRepository(UnitOfWork session) : IImportIssueRepository
{
    public Task AppendAsync(FeedVersionId versionId, ImportIssueLog issues, CancellationToken ct)
    {
        var list = issues.Issues;
        if (list.Count == 0) return Task.CompletedTask;

        var parameters = new
        {
            version = versionId.Value,
            files = list.Select(i => i.File).ToArray(),
            rowNumbers = list.Select(i => i.FirstRowNumber).ToArray(),
            columns = list.Select(i => i.Column).ToArray(),
            severities = list.Select(i => IssueSeverities.ToDb(i.Severity)).ToArray(),
            codes = list.Select(i => i.Code).ToArray(),
            messages = list.Select(Message).ToArray(),
            occurrences = list.Select(i => (int)Math.Clamp(i.Occurrences, 1, int.MaxValue)).ToArray(),
        };
        return session.WriteAsync((connection, transaction) => connection.ExecuteAsync(new CommandDefinition(
            Sql.Get("Schedule.InsertImportIssues"), parameters, transaction, cancellationToken: ct)), ct);
    }

    private static string Message(ImportIssue issue) =>
        issue.Samples.Count == 0
            ? issue.Message
            : $"{issue.Message} Samples: {string.Join(", ", issue.Samples.Select(s => $"'{s}'"))}";
}
