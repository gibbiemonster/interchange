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

using System.ComponentModel;
using Interchange.Domain.Schedule;
using Interchange.Domain.SharedKernel;

namespace Interchange.Domain.Registry;

public sealed class Feed : AggregateRoot<FeedId>
{
    public static readonly TimeSpan DefaultStalenessThreshold = TimeSpan.FromMinutes(3);

    private readonly List<RealtimeSource> _realtimeSources;

    public OrgId OrgId { get; }
    public FeedSlug Slug { get; }
    public string Name { get; private set; }
    public StaticSource? StaticSource { get; private set; }
    public RefreshPolicy RefreshPolicy { get; private set; }
    public AgencyFilter AgencyFilter { get; private set; }
    public QuirkSet? Quirks { get; private set; }

    public FeedAuth Auth { get; private set; }

    public ImportGateOverrides GateOverrides { get; private set; }

    public TimeSpan StalenessThreshold { get; private set; }

    public bool Enabled { get; private set; }
    public FeedVersionId? ActiveVersionId { get; private set; }
    public IReadOnlyList<RealtimeSource> RealtimeSources => _realtimeSources;

    private Feed(
        FeedId id, OrgId orgId, FeedSlug slug, string name, StaticSource? staticSource, RefreshPolicy refreshPolicy,
        AgencyFilter agencyFilter, QuirkSet? quirks, FeedAuth auth, ImportGateOverrides gateOverrides,
        TimeSpan stalenessThreshold, bool enabled, FeedVersionId? activeVersionId, IEnumerable<RealtimeSource> realtimeSources) : base(id)
    {
        OrgId = orgId;
        Slug = slug;
        Name = name;
        StaticSource = staticSource;
        RefreshPolicy = refreshPolicy;
        AgencyFilter = agencyFilter;
        Quirks = quirks;
        Auth = auth;
        GateOverrides = gateOverrides;
        StalenessThreshold = stalenessThreshold;
        Enabled = enabled;
        ActiveVersionId = activeVersionId;
        _realtimeSources = [.. realtimeSources];
    }

    public static Feed Register(OrgId orgId, FeedSlug slug, string name, StaticSource? staticSource, RefreshPolicy refreshPolicy)
    {
        if (orgId.Equals(default(OrgId))) throw new DomainException("Assign the feed to a persisted org.");
        EnsureRefreshable(refreshPolicy, staticSource);
        return new Feed(default, orgId, slug, RequireName(name), staticSource, refreshPolicy,
            AgencyFilter.None, quirks: null, FeedAuth.None, ImportGateOverrides.None, DefaultStalenessThreshold,
            enabled: true, activeVersionId: null, []);
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public static Feed Rehydrate(
        FeedId id, OrgId orgId, FeedSlug slug, string name, StaticSource? staticSource, RefreshPolicy refreshPolicy,
        AgencyFilter agencyFilter, QuirkSet? quirks, FeedAuth auth, ImportGateOverrides gateOverrides,
        TimeSpan stalenessThreshold, bool enabled, FeedVersionId? activeVersionId, IEnumerable<RealtimeSource> realtimeSources) =>
        new(id, orgId, slug, RequireStoredName(name), staticSource, refreshPolicy, agencyFilter, quirks, auth, gateOverrides, stalenessThreshold,
            enabled, activeVersionId, realtimeSources);

    public void Rename(string name) => Name = RequireName(name);

    public void ChangeStaticRefresh(StaticSource? staticSource, RefreshPolicy refreshPolicy)
    {
        EnsureRefreshable(refreshPolicy, staticSource);
        StaticSource = staticSource;
        RefreshPolicy = refreshPolicy;
    }

    public void ChangeAgencyFilter(AgencyFilter agencyFilter) => AgencyFilter = agencyFilter;

    public void ChangeQuirks(QuirkSet? quirks) => Quirks = quirks;

    public void ChangeAuth(FeedAuth auth) => Auth = auth ?? throw new DomainException("Provide feed auth; use FeedAuth.None for none.");

    public void ChangeGateOverrides(ImportGateOverrides overrides)
    {
        if (overrides is null) throw new DomainException("Provide gate overrides; use ImportGateOverrides.None for none.");
        GateOverrides = overrides;
    }

    public void ChangeStalenessThreshold(TimeSpan threshold)
    {
        if (threshold <= TimeSpan.Zero) throw new DomainException($"Set the staleness threshold above zero, got {threshold}.");
        StalenessThreshold = threshold;
    }

    public void Enable() => Enabled = true;

    public void Disable() => Enabled = false;

    public RealtimeSource AddRealtimeSource(RealtimeFeedKinds kinds, string url, TimeSpan pollInterval)
    {
        var source = RealtimeSource.Create(kinds, url, pollInterval);
        EnsureUniqueUrl(source.Url, except: null);
        _realtimeSources.Add(source);
        return source;
    }

    public void ReviseRealtimeSource(RealtimeSourceId id, RealtimeFeedKinds kinds, string url, TimeSpan pollInterval)
    {
        var source = FindRealtimeSource(id);
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri)) EnsureUniqueUrl(uri, except: source);
        source.Revise(kinds, url, pollInterval);
    }

    public void EnableRealtimeSource(RealtimeSourceId id) => FindRealtimeSource(id).SetEnabled(true);

    public void DisableRealtimeSource(RealtimeSourceId id) => FindRealtimeSource(id).SetEnabled(false);

    public void RemoveRealtimeSource(RealtimeSourceId id) => _realtimeSources.Remove(FindRealtimeSource(id));

    internal void SetActiveVersion(FeedVersionId versionId, DateTimeOffset now)
    {
        var previous = ActiveVersionId;
        ActiveVersionId = versionId;
        Raise(new FeedVersionActivated(Id, versionId, previous, now));
    }

    private RealtimeSource FindRealtimeSource(RealtimeSourceId id) =>
        _realtimeSources.FirstOrDefault(s => s.Id.Equals(id))
        ?? throw new DomainException($"Check that feed '{Slug}' has realtime source {id}.");

    private void EnsureUniqueUrl(Uri url, RealtimeSource? except)
    {
        if (_realtimeSources.Any(s => !ReferenceEquals(s, except) && s.Url == url))
            throw new DomainException($"In feed '{Slug}', poll {url} only once.");
    }

    private static void EnsureRefreshable(RefreshPolicy policy, StaticSource? staticSource)
    {
        if (policy.Mode == RefreshMode.Interval && staticSource is null)
            throw new DomainException("Give the feed a static source URL for its interval refresh policy.");
    }

    private static string RequireName(string name) => RequireStoredName(name).Trim();

    private static string RequireStoredName(string name) =>
        string.IsNullOrWhiteSpace(name) ? throw new DomainException("Provide a feed name.") : name;
}
