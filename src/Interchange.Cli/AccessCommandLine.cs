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

using System.Text.Json;
using Interchange.Application;
using Interchange.Application.Access;
using Interchange.Application.Admin;
using Interchange.Application.Registry;

namespace Interchange.Cli;

/// <summary>Orgs, API keys and the change log.</summary>
internal static class AccessCommandLine
{
    public static readonly Command[] All =
    [
        new("org list [--json]", "List the organizations feeds belong to", async s =>
            s.Show((await s.Get<IFeedCatalog>().ListOrgsAsync(s.Ct)).Select(o => new { org = o.Slug, o.Name, o.Region, o.Website, o.Attribution }))),

        new("org add <org> --name <name> [--region <region>] [--website <url>] [--attribution <text>]", "Add an organization", async s =>
        {
            await s.Get<OrgCommands>().CreateAsync(s["org"]!, new OrgDetails(s["--name"]!, s["--region"], s["--website"], s["--attribution"]), s.Ct);
            s.Say($"Added {s["org"]}.");
        }),

        new("org set <org> [--name <name>] [--region <region>] [--website <url>] [--attribution <text>]", "Change an organization", async s =>
        {
            s.RequireAny("--name", "--region", "--website", "--attribution");
            var org = await OrgAsync(s, s["org"]!);
            await s.Get<OrgCommands>().UpdateAsync(org.OrgId, new OrgDetails(
                s["--name"] ?? org.Name, Text("--region", org.Region), Text("--website", org.Website), Text("--attribution", org.Attribution)), s.Ct);
            s.Say($"Saved {org.Slug}.");

            string? Text(string option, string? current) => s[option] is { } value ? Values.Unless(value, text => text) : current;
        }, "Use none to clear a value."),

        new("key list [--json]", "List API key names", async s =>
            s.Show((await s.Reads.ListApiClientsAsync(s.Ct)).Select(k => new { id = k.Id.Value, k.Name, k.Enabled, k.CreatedAt }))),

        new("key create <name>", "Make an API key and show it once", async s =>
        {
            var key = await s.Get<ApiClientCommands>().IssueAsync(s["name"]!, s.Ct);
            s.Say("Copy this key now. It is shown only once:");
            s.Terminal.Out.WriteLine(key);
        }),

        new("key enable <key>", "Let a disabled API key work again", s => SetKeyEnabledAsync(s, true), KeyNotes),
        new("key disable <key>", "Stop an API key from working", s => SetKeyEnabledAsync(s, false), KeyNotes),

        new("key delete <key> [--yes]", "Delete an API key", async s =>
        {
            var key = await KeyAsync(s);
            s.Confirm($"Delete the key '{key.Name}' for good?");
            await s.Get<ApiClientCommands>().DeleteAsync(key.Id, s.Ct);
            s.Say($"Deleted {key.Name}.");
        }, KeyNotes),

        new("log [--entity <table>] [--actor <name>] [--before <id>] [--limit <count>] [--json]", "Show who changed what, newest first", async s =>
        {
            var query = new AuditQuery(s["--entity"], s["--actor"], s["--before"] is { } before ? Values.Id(before) : null, s["--limit"] is { } limit ? checked((int)Values.Id(limit)) : 20);
            s.Show((await s.Reads.ListAuditAsync(query, s.Ct)).Select(e =>
                new { id = e.AuditId, e.At, e.Actor, action = e.Action.ToLowerInvariant(), e.Entity, e.EntityId, changes = Changes(e) }));
        }, "Use one of these tables: orgs, feeds, feed_realtime_sources, feed_secrets, api_clients."),
    ];

    private const string KeyNotes = "Give <key> as the key's name, or its number from 'key list'.";

    public static async Task<OrgRow> OrgAsync(Session s, string slug) =>
        (await s.Get<IFeedCatalog>().ListOrgsAsync(s.Ct)).FirstOrDefault(o => o.Slug == slug)
        ?? throw new NotFoundException($"Check that org '{slug}' exists. Run 'org list' to see them.");

    /// <summary>What changed, field by field. The times rows were saved at are left out: the entry has its own.</summary>
    private static IEnumerable<string> Changes(AuditEntry entry)
    {
        var (before, after) = (Fields(entry.Before), Fields(entry.After));
        return before.Keys.Union(after.Keys).Except(["created_at", "updated_at"]).Select(name => (before.GetValueOrDefault(name), after.GetValueOrDefault(name)) switch
        {
            ({ } was, { } now) => $"{name}: {was} → {now}",
            var (was, now) => $"{name}: {was ?? now}",
        });

        static Dictionary<string, string> Fields(string? json) => json is null ? []
            : JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!.ToDictionary(field => field.Key, field => JsonSerializer.Serialize(field.Value));
    }

    private static async Task SetKeyEnabledAsync(Session s, bool enabled)
    {
        var key = await KeyAsync(s);
        await s.Get<ApiClientCommands>().SetEnabledAsync(key.Id, enabled, s.Ct);
        s.Say($"{(enabled ? "Enabled" : "Disabled")} {key.Name}.");
    }

    private static async Task<ApiClientListRow> KeyAsync(Session s)
    {
        var wanted = s["key"]!;
        var keys = await s.Reads.ListApiClientsAsync(s.Ct);
        return keys.Where(k => k.Name == wanted).ToArray() switch
        {
            [var only] => only,
            [] => keys.FirstOrDefault(k => k.Id.Value.ToString() == wanted) ?? throw new NotFoundException($"Check that key '{wanted}' exists. Run 'key list' to see them."),
            var several => throw new UsageException($"Use a number for one of the {several.Length} keys called '{wanted}': {string.Join(", ", several.Select(k => k.Id.Value))}."),
        };
    }
}
