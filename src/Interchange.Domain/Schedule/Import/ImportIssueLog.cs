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

namespace Interchange.Domain.Schedule.Import;

public sealed class ImportIssueLog(int maxSamplesPerIssue = ImportIssueLog.DefaultMaxSamples)
{
    public const int DefaultMaxSamples = 5;

    private readonly Lock _gate = new();
    private readonly Dictionary<(string? File, string? Column, string Code), Entry> _entries = [];
    private readonly List<(string? File, string? Column, string Code)> _order = [];
    private long _skippedRows;
    private readonly Dictionary<string, long> _skippedByFile = new(StringComparer.Ordinal);

    public void Record(
        IssueSeverity severity, string code, string message,
        string? file = null, string? column = null, long? rowNumber = null, string? sample = null, long occurrences = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(occurrences);
        var key = (file, column, code);
        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var entry))
            {
                entry = new Entry(severity, message);
                _entries.Add(key, entry);
                _order.Add(key);
            }
            entry.Occurrences += occurrences;
            if (severity > entry.Severity) entry.Severity = severity;
            if (rowNumber is { } row && (entry.FirstRow is null || row < entry.FirstRow)) entry.FirstRow = row;
            if (sample is not null && entry.Samples.Count < maxSamplesPerIssue && !entry.Samples.Contains(sample))
                entry.Samples.Add(sample);
        }
    }

    public void RecordSkippedRow(string file, long rowNumber, string code, string message, string? column = null, string? sample = null)
    {
        Record(IssueSeverity.Error, code, message, file, column, rowNumber, sample);
        lock (_gate)
        {
            _skippedRows++;
            _skippedByFile[file] = _skippedByFile.GetValueOrDefault(file) + 1;
        }
    }

    public long SkippedRows
    {
        get { lock (_gate) return _skippedRows; }
    }

    public IReadOnlyDictionary<string, long> SkippedRowsByFile
    {
        get { lock (_gate) return new Dictionary<string, long>(_skippedByFile, StringComparer.Ordinal); }
    }

    public IReadOnlyList<ImportIssue> Issues
    {
        get
        {
            lock (_gate)
            {
                return _order.Select(k =>
                {
                    var e = _entries[k];
                    return new ImportIssue(k.File, k.Column, k.Code, e.Severity, e.Message, e.Occurrences, e.FirstRow, [.. e.Samples]);
                }).ToArray();
            }
        }
    }

    public int Count
    {
        get { lock (_gate) return _entries.Count; }
    }

    public bool HasErrors
    {
        get { lock (_gate) return _entries.Values.Any(e => e.Severity == IssueSeverity.Error); }
    }

    private sealed class Entry(IssueSeverity severity, string message)
    {
        public IssueSeverity Severity { get; set; } = severity;
        public string Message { get; } = message;
        public long Occurrences { get; set; }
        public long? FirstRow { get; set; }
        public List<string> Samples { get; } = [];
    }
}
