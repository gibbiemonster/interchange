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

using Interchange.Application;
using Interchange.Application.Admin;
using Interchange.Application.Registry;
using Interchange.Application.Schedule;
using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Domain.SharedKernel;

namespace Interchange.Cli;

/// <summary>Feeds, and what belongs to one: its live sources, secrets and schedule versions.</summary>
internal static class FeedCommandLine
{
    private static readonly TimeSpan RefreshDue = TimeSpan.FromDays(90);

    public static readonly Command[] All =
    [
        new("status [--json]", "Show every feed and its problems", StatusAsync),

        new("feed show <feed> [--json]", "Show a feed's settings, live sources and schedule versions", ShowAsync),

        new("feed add <slug> --org <org> --name <name> [--url <url>] [--refresh <every>]", "Add a feed", async s =>
        {
            var org = await AccessCommandLine.OrgAsync(s, s["--org"]!);
            await s.Get<FeedCommands>().RegisterAsync(new RegisterFeed(
                org.OrgId, s["slug"]!, s["--name"]!,
                s["--url"] is { } url ? StaticSource.Create(url) : null,
                Values.Refresh(s["--refresh"] ?? "manual")), s.Ct);
            s.Say($"Added {s["slug"]}.");
        }, "Set --refresh to how often to look for a new schedule, like 6h or 1d. Without it, only 'feed refresh' does."),

        new("""
            feed set <feed> [--name <name>] [--url <url>] [--refresh <every>] [--enable] [--disable] [--stale-after <time>]
                [--agencies <ids>] [--auth <how>] [--quirks <name>] [--max-row-change <ratio>] [--max-skipped <ratio>]
                [--max-table-loss <ratio>] [--max-short-trips <count>] [--require-calendar <yes-or-no>]
            """, "Change a feed's settings", SetAsync, """
            --url               set the schedule's URL
            --refresh           choose how often to look for a new one: manual, or a time like 6h
            --stale-after       ignore live data once it is older than this
            --agencies          import only these agencies: 1,2
            --auth              use header:NAME:SECRET, query:NAME:SECRET or hash:NAME:SECRET, with a secret from 'secret set'
            --max-row-change    set how much a file may grow or shrink before a new schedule is held back: 0.5 is half
            --max-skipped       set how many of a schedule's rows may be unusable
            --max-table-loss    set how much of one file may be unusable
            --max-short-trips   set how many trips may have fewer than two stops
            --require-calendar  set whether a schedule must say which days it runs

            Use none to clear a setting or go back to its default.
            """),

        new("feed refresh <feed>", "Look for a new schedule now", async s =>
        {
            await s.Get<RequestStaticImportHandler>().HandleAsync(new RequestStaticRefresh((await s.FeedAsync()).FeedId), s.Ct);
            s.Say("Queued. Run 'feed show' for the result once it's done.");
        }),

        new("feed upload <feed> <file>", "Import a schedule from a GTFS zip", async s =>
        {
            var feed = await s.FeedAsync();
            await using var archive = s["file"] == "-" ? s.Terminal.OpenInput() : File.OpenRead(s["file"]!);
            await s.Get<RequestStaticImportHandler>().HandleAsync(new RequestStaticUpload(feed.FeedId, archive), s.Ct);
            s.Say("Queued. Run 'feed show' for the result once it's done.");
        }, "Use - to read the file from standard input. That is how to get a file into a container."),

        new("feed activate <feed> <version> [--yes]", "Use a schedule version, or go back to an earlier one", ActivateAsync),

        new("feed issues <feed> [<version>] [--json]", "Show problems with a schedule version, or with the newest", async s =>
        {
            var version = await VersionAsync(s, await s.FeedAsync());
            if (!s.Has("--json")) s.Say($"Version {version.Id}:");
            s.Show((await s.Reads.ListIssuesAsync(version.Id, s.Ct)).Select(i => new { i.Severity, i.Code, i.File, i.Column, count = i.Occurrences, i.FirstRow, i.Message }));
        }),

        new("source add <feed> <url> --kinds <kinds> --every <time>", "Add a live source to a feed", async s =>
        {
            await s.Get<FeedCommands>().AddRealtimeSourceAsync((await s.FeedAsync()).FeedId, Values.Kinds(s["--kinds"]!), s["url"]!, Values.Duration(s["--every"]!), s.Ct);
            s.Say("Added.");
        }, SourceNotes),

        new("source set <source-id> [--kinds <kinds>] [--url <url>] [--every <time>] [--enable] [--disable]", "Change a live source", async s =>
        {
            s.RequireAny("--kinds", "--url", "--every", "--enable", "--disable");
            var enabled = s.Enabled;
            var source = await s.SourceAsync();
            var commands = s.Get<FeedCommands>();
            if (s.Has("--kinds") || s.Has("--url") || s.Has("--every"))
            {
                await commands.ReviseRealtimeSourceAsync(source.FeedId, source.SourceId,
                    s["--kinds"] is { } kinds ? Values.Kinds(kinds) : source.Kinds,
                    s["--url"] ?? source.Url,
                    s["--every"] is { } every ? Values.Duration(every) : source.PollInterval, s.Ct);
            }
            if (enabled is { } on) await commands.SetRealtimeSourceEnabledAsync(source.FeedId, source.SourceId, on, s.Ct);
            s.Say($"Saved source {source.SourceId}.");
        }, SourceNotes),

        new("source remove <source-id> [--yes]", "Remove a live source", async s =>
        {
            var source = await s.SourceAsync();
            s.Confirm($"Remove source {source.SourceId} ({Values.Kinds(source.Kinds)} from {source.Url})?");
            await s.Get<FeedCommands>().RemoveRealtimeSourceAsync(source.FeedId, source.SourceId, s.Ct);
            s.Say($"Removed source {source.SourceId}.");
        }),

        new("secret set <feed> <name>", "Save a key or password a feed needs", async s =>
        {
            var feed = await s.FeedAsync();
            if (s.Terminal.Interactive) s.Terminal.Error.Write($"Enter the value of {s["name"]} (input is hidden): ");
            var value = s.Terminal.Interactive ? s.Terminal.ReadHidden() : s.Terminal.ReadLine();
            var secret = FeedSecret.Create(s["name"]!, value?.Trim() ?? "");
            await s.Get<FeedCommands>().SetSecretAsync(feed.FeedId, secret, s.Ct);
            s.Say($"Saved {secret.Name}.");
        }, "Prompt for the value, or read it from standard input. Do not pass it on the command line, which shells remember."),

        new("secret delete <feed> <name> [--yes]", "Delete a feed's secret", async s =>
        {
            var feed = await s.FeedAsync();
            var name = s["name"]!;
            if ((await s.Reads.ListSecretsAsync(feed.FeedId, s.Ct)).All(secret => secret.Name != name)) throw new NotFoundException($"Check that {feed.Slug} has a secret named '{name}'.");
            s.Confirm($"Delete {feed.Slug}'s secret '{name}' for good?");
            await s.Get<FeedCommands>().DeleteSecretAsync(feed.FeedId, name, s.Ct);
            s.Say($"Deleted {name}.");
        }),
    ];

    private const string SourceNotes = "Set --kinds to any of trips, vehicles and alerts, separated by commas. Set --every to how often to fetch, like 60s.";

    private static async Task StatusAsync(Session s)
    {
        var now = s.Get<TimeProvider>().GetUtcNow();
        var sources = (await s.Reads.ListRealtimeSourcesAsync(s.Ct)).ToLookup(source => source.FeedId);
        s.Show((await s.Reads.ListFeedsAsync(s.Ct)).Select(f => new
        {
            feed = f.Slug,
            f.Enabled,
            version = f.ActiveVersionId?.Value,
            serviceEnds = f.ServiceEndDate,
            refresh = Values.Refresh(f.RefreshPolicy),
            f.LastRefreshedAt,
            live = sources[f.FeedId].Select(source => $"{Values.Kinds(source.Kinds)} {Health(source, f.StalenessThreshold, now)}")
                .CountBy(health => health).Select(same => same.Value == 1 ? same.Key : $"{same.Key} x{same.Value}"),
            problems = Problems(f, sources[f.FeedId], now),
        }));
    }

    private static IEnumerable<string> Problems(AdminFeedRow feed, IEnumerable<AdminRealtimeSourceRow> sources, DateTimeOffset now)
    {
        if (!feed.Enabled) yield break;
        if (feed.ActiveVersionId is null) yield return "no active version";
        if (feed.ConsecutiveFailures > 0) yield return $"schedule failed {feed.ConsecutiveFailures}x: {feed.LastError}";
        else if (feed.LastRefreshedAt is not { } at || now - at > RefreshDue) yield return $"schedule not checked for {RefreshDue.TotalDays:0} days";
        foreach (var source in sources.Where(source => source.Enabled && source.ConsecutiveFailures > 0))
            yield return $"source {source.SourceId} failed {source.ConsecutiveFailures}x: {source.LastError}";
    }

    private static string Health(AdminRealtimeSourceRow source, TimeSpan stalenessThreshold, DateTimeOffset now) => !source.Enabled ? "disabled"
        : RealtimeHealth.Evaluate(source.LastHeaderTimestamp, source.LastSuccessAt, source.PollInterval, stalenessThreshold, now).ToString().ToLowerInvariant();

    private static async Task ShowAsync(Session s)
    {
        var feed = await s.FeedDetailAsync();
        var now = s.Get<TimeProvider>().GetUtcNow();
        var issues = (await s.Reads.CountIssuesAsync(feed.FeedId, s.Ct)).ToLookup(i => i.VersionId);
        var gates = feed.GateOverrides;
        s.Show(new
        {
            feed = feed.Slug.Value,
            feed.Name,
            feed.Enabled,
            url = feed.StaticSource?.ToString(),
            refresh = Values.Refresh(feed.RefreshPolicy),
            lastChecked = feed.FetchStatus?.LastCheckedAt,
            lastResult = feed.FetchStatus?.LastOutcome,
            feed.FetchStatus?.LastError,
            staleAfter = Values.Duration(feed.StalenessThreshold),
            agencies = feed.AgencyFilter.AgencyIds,
            auth = Values.Auth(feed.Auth),
            quirks = feed.Quirks?.Name,
            maxRowChange = gates.MaxRowCountChange,
            maxSkipped = gates.MaxSkipRatio,
            maxTableLoss = gates.MaxTableLossRatio,
            maxShortTrips = gates.MaxTripsWithFewerThanTwoStopTimes,
            requireCalendar = gates.RequireServiceCalendar,
            sources = feed.RealtimeSources.Select(source => new
            {
                id = source.SourceId.Value,
                kinds = Values.Kinds(source.Kinds),
                every = Values.Duration(source.PollInterval),
                status = Health(source, feed.StalenessThreshold, now),
                source.LastSuccessAt,
                source.Url,
                source.LastError,
            }),
            secrets = (await s.Reads.ListSecretsAsync(feed.FeedId, s.Ct)).Select(secret => new { secret.Name, secret.UpdatedAt }),
            versions = ((await s.Reads.GetFeedVersionsAsync(feed.FeedId, s.Ct))?.Versions ?? []).Select(v => new
            {
                version = v.Id.Value,
                v.Status,
                v.FetchedAt,
                v.ActivatedAt,
                serviceStarts = v.Metadata?.ServiceStartDate,
                serviceEnds = v.Metadata?.ServiceEndDate,
                stops = v.Stats?.Rows("stops"),
                trips = v.Stats?.Rows("trips"),
                issues = issues[v.Id].Select(i => $"{i.Issues} {i.Severity.ToString().ToLowerInvariant()}"),
                v.Error,
            }),
        });
    }

    private static async Task SetAsync(Session s)
    {
        s.RequireAny("--name", "--url", "--refresh", "--enable", "--disable", "--stale-after", "--agencies", "--auth", "--quirks",
            "--max-row-change", "--max-skipped", "--max-table-loss", "--max-short-trips", "--require-calendar");
        var feed = await s.FeedDetailAsync();
        var gates = feed.GateOverrides;
        await s.Get<FeedCommands>().EditAsync(new EditFeed(
            feed.FeedId,
            feed.Version,
            s["--name"] ?? feed.Name,
            s["--url"] is { } url ? Values.Unless(url, StaticSource.Create) : feed.StaticSource,
            s["--refresh"] is { } refresh ? Values.Refresh(refresh) : feed.RefreshPolicy,
            s.Enabled ?? feed.Enabled,
            s["--stale-after"] is { } stale ? stale == "none" ? Feed.DefaultStalenessThreshold : Values.Duration(stale) : feed.StalenessThreshold,
            s["--agencies"] is { } agencies ? Values.Agencies(agencies) : feed.AgencyFilter,
            s["--auth"] is { } auth ? Values.Auth(auth) : feed.Auth,
            new ImportGateOverrides
            {
                MaxRowCountChange = s["--max-row-change"] is { } rows ? Values.Number(rows) : gates.MaxRowCountChange,
                MaxSkipRatio = s["--max-skipped"] is { } skipped ? Values.Number(skipped) : gates.MaxSkipRatio,
                MaxTableLossRatio = s["--max-table-loss"] is { } loss ? Values.Number(loss) : gates.MaxTableLossRatio,
                MaxTripsWithFewerThanTwoStopTimes = s["--max-short-trips"] is { } trips ? Values.Count(trips) : gates.MaxTripsWithFewerThanTwoStopTimes,
                RequireServiceCalendar = s["--require-calendar"] is { } calendar ? Values.YesNo(calendar) : gates.RequireServiceCalendar,
            },
            s["--quirks"] is { } quirks ? Values.Unless(quirks, QuirkSet.Named) : feed.Quirks), s.Ct);
        s.Say($"Saved {feed.Slug}.");
    }

    private static async Task ActivateAsync(Session s)
    {
        var feed = await s.FeedAsync();
        var version = await VersionAsync(s, feed);
        if (version.Id == feed.ActiveVersionId) throw new DomainException($"Choose another version. {feed.Slug} already uses version {version.Id}.");
        s.Confirm($"Use version {version.Id} for {feed.Slug}{(feed.ActiveVersionId is { } current ? $" instead of {current}" : "")}? It's {version.Status.ToString().ToLowerInvariant()}, "
            + $"with service from {version.Metadata?.ServiceStartDate:yyyy-MM-dd} to {version.Metadata?.ServiceEndDate:yyyy-MM-dd}.");
        var (_, dropped) = await s.Get<ActivateWithRetentionHandler>().HandleAsync(new ActivateFeedVersion(feed.FeedId, version.Id), s.Ct);
        s.Say($"{feed.Slug} now uses version {version.Id}." + (dropped.Count > 0 ? $" Cleaned up old versions: {string.Join(", ", dropped)}." : ""));
    }

    /// <summary>The version that was asked for, if it's this feed's. Without one, the newest.</summary>
    private static async Task<AdminVersionRow> VersionAsync(Session s, AdminFeedRow feed)
    {
        var versions = (await s.Reads.GetFeedVersionsAsync(feed.FeedId, s.Ct))?.Versions ?? [];
        var id = s["version"] is { } wanted ? Values.Id(wanted) : (long?)null;
        return versions.FirstOrDefault(v => id is null || v.Id.Value == id)
            ?? throw new NotFoundException(id is null ? $"Check that {feed.Slug} has versions. It has none yet." : $"Check that {feed.Slug} has version {id}. Run 'feed show' to see them.");
    }
}
