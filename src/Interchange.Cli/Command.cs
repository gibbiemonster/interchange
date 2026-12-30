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

using System.Text.RegularExpressions;

namespace Interchange.Cli;

/// <summary>The command line doesn't fit the command. Exits with 2, where a refused change exits with 1.</summary>
internal sealed class UsageException(string message) : Exception(message);

/// <summary>
/// One command. Its usage line is both the help and the grammar, so the two can't disagree:
/// <c>feed add &lt;slug&gt; --org &lt;org&gt; [--url &lt;url&gt;] [--yes]</c>.
/// </summary>
internal sealed partial class Command
{
    private readonly record struct Part(string Name, bool Optional, bool TakesValue);

    private readonly List<Part> _arguments = [];
    private readonly Dictionary<string, Part> _options = [];

    public string Usage { get; }
    public string Summary { get; }
    public string? Notes { get; }
    public Func<Session, Task> Run { get; }
    public string[] Words { get; }

    public Command(string usage, string summary, Func<Session, Task> run, string? notes = null)
    {
        (Usage, Summary, Run, Notes) = (usage, summary, run, notes);
        Words = [.. usage.Split(' ').TakeWhile(word => char.IsLetter(word[0]))];
        foreach (Match part in PartPattern().Matches(usage))
        {
            var optional = part.Groups["optional"].Success;
            if (part.Groups["option"] is { Success: true } option) _options.Add(option.Value, new Part(option.Value, optional, part.Groups["value"].Success));
            else _arguments.Add(new Part(part.Groups["argument"].Value, optional, TakesValue: true));
        }
    }

    public bool Matches(IReadOnlyList<string> args) => args.Take(Words.Length).SequenceEqual(Words);

    public IReadOnlyDictionary<string, string> Parse(IEnumerable<string> args)
    {
        var values = new Dictionary<string, string>();
        var arguments = new Queue<Part>(_arguments);
        using var rest = args.Skip(Words.Length).GetEnumerator();
        while (rest.MoveNext())
        {
            var (name, inline) = rest.Current.Split('=', 2) is [var before, var after] && before.StartsWith("--") ? (before, after) : (rest.Current, null);
            if (!name.StartsWith("--"))
            {
                if (!arguments.TryDequeue(out var argument)) throw new UsageException($"Remove the extra argument '{name}'.");
                values.Add(argument.Name, name);
                continue;
            }
            if (!_options.TryGetValue(name, out var option)) throw new UsageException($"Check the spelling of {name}, or remove it.");
            if (!option.TakesValue && inline is not null) throw new UsageException($"Remove the value from {name}.");
            if (option.TakesValue && inline is null) inline = rest.MoveNext() ? rest.Current : throw new UsageException($"Give {name} a value.");
            if (!values.TryAdd(name, inline ?? "")) throw new UsageException($"Give {name} only once.");
        }
        if (arguments.TryPeek(out var missing) && !missing.Optional) throw new UsageException($"Give <{missing.Name}>.");
        if (_options.Values.FirstOrDefault(o => !o.Optional && !values.ContainsKey(o.Name)) is { Name: { } required }) throw new UsageException($"Give {required}.");
        return values;
    }

    [GeneratedRegex(@"(?<optional>\[)?(?:(?<option>--[a-z-]+)(?<value> <[^>]+>)?|<(?<argument>[a-z-]+)>)")]
    private static partial Regex PartPattern();
}
