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

using System.Data.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Interchange.Application;
using Interchange.Domain.SharedKernel;
using Interchange.Extensions;
using Interchange.Infrastructure;

namespace Interchange.Cli;

/// <summary>Every command there is, and how one is picked and run.</summary>
internal static class Commands
{
    public const string ActorSetting = "INTERCHANGE_ACTOR";

    private static readonly Command Migrate = new("migrate", "Bring the database up to date", _ => Task.CompletedTask);

    private static readonly Command[] All = [.. FeedCommandLine.All, .. AccessCommandLine.All, Migrate];

    public static async Task<int> RunAsync(string[] args, IConfiguration configuration, Terminal terminal, CancellationToken ct)
    {
        var command = All.FirstOrDefault(c => c.Matches(args));
        try
        {
            if (args.Length == 0 || args[0] is "help" or "--help" || args.Contains("--help"))
            {
                WriteHelp(terminal.Out, command, args);
                return 0;
            }
            if (command is null)
            {
                WriteHelp(terminal.Error, null, args);
                return 2;
            }
            var values = command.Parse(args);
            if (command == Migrate) MigrationRunner.Run(ConnectionString(configuration));
            else await RunAsync(command, values, configuration, terminal, ct);
            return 0;
        }
        catch (UsageException ex)
        {
            terminal.Error.WriteLine(ex.Message);
            terminal.Error.WriteLine($"Usage: {command!.Usage}");
            return 2;
        }
        catch (Exception ex) when (ex is DomainException or NotFoundException or DbException or IOException or UnauthorizedAccessException)
        {
            terminal.Error.WriteLine(ex.Message);
            return 1;
        }
        catch (ConcurrencyConflictException)
        {
            terminal.Error.WriteLine("Try again. Someone else changed this at the same time, so nothing was saved.");
            return 1;
        }
        catch (DeclinedException)
        {
            terminal.Error.WriteLine("Nothing was changed.");
            return 1;
        }
    }

    private static async Task RunAsync(
        Command command, IReadOnlyDictionary<string, string> values, IConfiguration configuration, Terminal terminal, CancellationToken ct)
    {
        ConnectionString(configuration);
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning).AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace));
        services.AddScoped<ICurrentActor>(_ => new Operator(configuration));
        services.AddInterchangeApplication();
        services.AddInterchangeInfrastructure(configuration);
        services.AddInterchangeQuirks();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        await command.Run(new Session(values, scope.ServiceProvider, terminal, ct));
    }

    private static string ConnectionString(IConfiguration configuration) =>
        InterchangeConnections.Postgres(configuration)
        ?? throw new NotFoundException("Set ConnectionStrings__Interchange to a database connection string.");

    private static void WriteHelp(TextWriter to, Command? command, string[] args)
    {
        if (command is not null)
        {
            to.WriteLine($"{command.Summary}.\n\nUsage: {command.Usage}");
            if (command.Notes is not null) to.WriteLine($"\n{command.Notes}");
            return;
        }
        var shown = All.Where(c => args.Length > 0 && c.Words[0] == args[0]).ToArray();
        if (shown.Length == 0) shown = All;
        var width = shown.Max(c => string.Join(' ', c.Words).Length);
        foreach (var c in shown) to.WriteLine($"{string.Join(' ', c.Words).PadRight(width)}  {c.Summary}");
        to.WriteLine("\nAdd --help to a command for its usage.");
    }

    /// <summary>Who the change log says did it. Inside a container everyone is the same user, so the name is passed in.</summary>
    private sealed class Operator(IConfiguration configuration) : ICurrentActor
    {
        public string Actor => configuration[ActorSetting] is { Length: > 0 } name ? name : Environment.UserName;
    }
}
