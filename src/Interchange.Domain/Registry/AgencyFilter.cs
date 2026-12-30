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

using Interchange.Domain.SharedKernel;

namespace Interchange.Domain.Registry;

public sealed class AgencyFilter : IEquatable<AgencyFilter>
{
    private readonly SortedSet<string> _agencyIds;

    private AgencyFilter(SortedSet<string> agencyIds) => _agencyIds = agencyIds;

    public static AgencyFilter None { get; } = new([]);

    public static AgencyFilter Of(IEnumerable<string> agencyIds)
    {
        var set = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var id in agencyIds)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new DomainException("Use non-blank agency filter entries.");
            set.Add(id.Trim());
        }
        return set.Count == 0 ? None : new AgencyFilter(set);
    }

    public IReadOnlyCollection<string> AgencyIds => _agencyIds;

    public bool IsEmpty => _agencyIds.Count == 0;

    public bool Allows(string agencyId) => IsEmpty || _agencyIds.Contains(agencyId);

    public AgencySelection Select(IReadOnlyCollection<string?> feedAgencyIds)
    {
        if (IsEmpty) return AgencySelection.All;
        var sole = feedAgencyIds.Count == 1 ? feedAgencyIds.First() : null;
        return new AgencySelection(_agencyIds, keepsUnassigned: sole is not null && Allows(sole));
    }

    public bool Equals(AgencyFilter? other) => other is not null && _agencyIds.SetEquals(other._agencyIds);

    public override bool Equals(object? obj) => Equals(obj as AgencyFilter);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var id in _agencyIds) hash.Add(id, StringComparer.Ordinal);
        return hash.ToHashCode();
    }

    public override string ToString() => IsEmpty ? "(all agencies)" : string.Join(",", _agencyIds);
}
