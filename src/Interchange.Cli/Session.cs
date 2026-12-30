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

using Microsoft.Extensions.DependencyInjection;
using Interchange.Application;
using Interchange.Application.Admin;
using Interchange.Domain.Registry;

namespace Interchange.Cli;

/// <summary>Whoever was asked didn't say yes.</summary>
internal sealed class DeclinedException : Exception;

/// <summary>One run of one command: what was typed, and what the command needs to do its work.</summary>
internal sealed class Session(IReadOnlyDictionary<string, string> values, IServiceProvider services, Terminal terminal, CancellationToken ct)
{
    public CancellationToken Ct => ct;
    public Terminal Terminal => terminal;
    public IAdminReadModel Reads => Get<IAdminReadModel>();

    /// <summary>An argument by its name, or an option by its name with the dashes. Null if it wasn't given.</summary>
    public string? this[string name] => values.GetValueOrDefault(name);

    public bool Has(string option) => values.ContainsKey(option);

    public T Get<T>() where T : notnull => services.GetRequiredService<T>();

    /// <summary>Whether --enable or --disable was given. Null if neither was.</summary>
    public bool? Enabled => (Has("--enable"), Has("--disable")) switch
    {
        (true, true) => throw new UsageException("Pass only one of --enable or --disable."),
        (true, _) => true,
        (_, true) => false,
        _ => null,
    };

    public void RequireAny(params string[] options)
    {
        if (!options.Any(Has)) throw new UsageException($"Nothing to change. Give at least one of {string.Join(", ", options)}.");
    }

    public void Say(string message) => terminal.Error.WriteLine(message);

    public void Show(object result) => Output.Write(terminal.Out, result, Has("--json"));

    public void Confirm(string question)
    {
        if (Has("--yes")) return;
        if (!terminal.Interactive) throw new UsageException($"{question} Add --yes to go ahead without being asked.");
        terminal.Error.Write($"{question} [y/N] ");
        if (terminal.ReadLine()?.Trim().ToLowerInvariant() is not ("y" or "yes")) throw new DeclinedException();
    }

    public async Task<AdminFeedRow> FeedAsync()
    {
        var slug = values["feed"];
        return (await Reads.ListFeedsAsync(ct)).FirstOrDefault(f => f.Slug == slug)
            ?? throw new NotFoundException($"Check that feed '{slug}' exists. Run 'status' to see them.");
    }

    public async Task<AdminFeedDetail> FeedDetailAsync() =>
        await Reads.GetFeedDetailAsync((await FeedAsync()).FeedId, ct) ?? throw new NotFoundException($"Check that feed '{values["feed"]}' exists.");

    public async Task<AdminRealtimeSourceRow> SourceAsync()
    {
        var id = Values.Id(values["source-id"]);
        return (await Reads.ListRealtimeSourcesAsync(ct)).FirstOrDefault(s => s.SourceId == new RealtimeSourceId(id))
            ?? throw new NotFoundException($"Check that source {id} exists. Run 'feed show' to see a feed's sources.");
    }
}
