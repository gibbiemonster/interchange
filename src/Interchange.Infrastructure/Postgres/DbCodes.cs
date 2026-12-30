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

using Interchange.Domain.Registry;
using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Import;

namespace Interchange.Infrastructure.Postgres;

internal static class RefreshPolicies
{
    private const string Interval = "interval";
    private const string Manual = "manual";

    public static string ModeToDb(RefreshMode mode) => mode == RefreshMode.Interval ? Interval : Manual;

    public static RefreshMode ModeFromDb(string mode) => mode switch
    {
        Interval => RefreshMode.Interval,
        Manual => RefreshMode.Manual,
        _ => throw new InvalidOperationException($"Check refresh_mode; '{mode}' is unknown."),
    };

    public static RefreshPolicy FromDb(string mode, double? intervalSeconds) => ModeFromDb(mode) switch
    {
        RefreshMode.Interval => RefreshPolicy.Rehydrate(RefreshMode.Interval, TimeSpan.FromSeconds(intervalSeconds
            ?? throw new InvalidOperationException("Set refresh_interval for refresh_mode 'interval'."))),
        _ => RefreshPolicy.Manual,
    };
}

internal static class FetchOutcomes
{
    public static string ToDb(StaticFetchOutcome outcome) => outcome switch
    {
        StaticFetchOutcome.Imported => "imported",
        StaticFetchOutcome.Unchanged => "unchanged",
        StaticFetchOutcome.NotModified => "not_modified",
        StaticFetchOutcome.FetchFailed => "fetch_failed",
        StaticFetchOutcome.ImportFailed => "import_failed",
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null),
    };

    public static StaticFetchOutcome FromDb(string outcome) => outcome switch
    {
        "imported" => StaticFetchOutcome.Imported,
        "unchanged" => StaticFetchOutcome.Unchanged,
        "not_modified" => StaticFetchOutcome.NotModified,
        "fetch_failed" => StaticFetchOutcome.FetchFailed,
        "import_failed" => StaticFetchOutcome.ImportFailed,
        _ => throw new InvalidOperationException($"Check the static fetch outcome; '{outcome}' is unknown."),
    };
}

internal static class StaticImportKinds
{
    private const string Refresh = "refresh";
    private const string Upload = "upload";

    public static string ToDb(StaticImportKind kind) => kind switch
    {
        StaticImportKind.Refresh => Refresh,
        StaticImportKind.Upload => Upload,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static StaticImportKind FromDb(string kind) => kind switch
    {
        Refresh => StaticImportKind.Refresh,
        Upload => StaticImportKind.Upload,
        _ => throw new InvalidOperationException($"Check the static import kind; '{kind}' is unknown."),
    };
}

internal static class RealtimeKinds
{
    private static readonly (RealtimeFeedKinds Kind, string Name)[] Names =
    [
        (RealtimeFeedKinds.TripUpdates, "trip_updates"),
        (RealtimeFeedKinds.VehiclePositions, "vehicle_positions"),
        (RealtimeFeedKinds.Alerts, "alerts"),
    ];

    public static string[] ToDb(RealtimeFeedKinds kinds) => [.. Names.Where(n => kinds.HasFlag(n.Kind)).Select(n => n.Name)];

    public static RealtimeFeedKinds FromDb(IEnumerable<string> names)
    {
        var kinds = RealtimeFeedKinds.None;
        foreach (var name in names)
        {
            var match = Array.Find(Names, n => n.Name == name);
            if (match.Name is null) throw new InvalidOperationException($"Check the realtime feed kind in transit.feed_realtime_sources; '{name}' is unknown.");
            kinds |= match.Kind;
        }
        return kinds;
    }
}

internal static class IssueSeverities
{
    public static string ToDb(IssueSeverity severity) => severity switch
    {
        IssueSeverity.Info => "info",
        IssueSeverity.Warning => "warning",
        IssueSeverity.Error => "error",
        _ => throw new ArgumentOutOfRangeException(nameof(severity), severity, null),
    };

    public static IssueSeverity FromDb(string severity) => severity switch
    {
        "info" => IssueSeverity.Info,
        "warning" => IssueSeverity.Warning,
        "error" => IssueSeverity.Error,
        _ => throw new InvalidOperationException($"Check the issue severity; '{severity}' is unknown."),
    };
}

internal static class VersionStatuses
{
    public static string ToDb(FeedVersionStatus status) => status switch
    {
        FeedVersionStatus.Loading => "loading",
        FeedVersionStatus.Ready => "ready",
        FeedVersionStatus.Active => "active",
        FeedVersionStatus.Superseded => "superseded",
        FeedVersionStatus.Failed => "failed",
        FeedVersionStatus.Dropped => "dropped",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };

    public static FeedVersionStatus FromDb(string status) => status switch
    {
        "loading" => FeedVersionStatus.Loading,
        "ready" => FeedVersionStatus.Ready,
        "active" => FeedVersionStatus.Active,
        "superseded" => FeedVersionStatus.Superseded,
        "failed" => FeedVersionStatus.Failed,
        "dropped" => FeedVersionStatus.Dropped,
        _ => throw new InvalidOperationException($"Check the feed version status; '{status}' is unknown."),
    };
}

internal static class ImportSources
{
    public static string ToDb(ImportSource source) => source == ImportSource.Url ? "url" : "upload";

    public static ImportSource FromDb(string source) => source == "url" ? ImportSource.Url : ImportSource.Upload;
}
