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

namespace Interchange.Domain.Registry;

public sealed class AgencySelection
{
    private readonly SortedSet<string> _agencyIds;

    internal AgencySelection(IEnumerable<string> agencyIds, bool keepsUnassigned, bool keepsAll = false)
    {
        _agencyIds = new SortedSet<string>(agencyIds, StringComparer.Ordinal);
        KeepsUnassigned = keepsUnassigned;
        KeepsAll = keepsAll;
    }

    public static AgencySelection All { get; } = new([], keepsUnassigned: true, keepsAll: true);

    public bool KeepsAll { get; }

    public IReadOnlyCollection<string> AgencyIds => _agencyIds;

    public bool KeepsUnassigned { get; }

    public bool Keeps(string? agencyId) => KeepsAll || (agencyId is null ? KeepsUnassigned : _agencyIds.Contains(agencyId));

    public override string ToString() =>
        KeepsAll ? "(all agencies)" : string.Join(",", _agencyIds) + (KeepsUnassigned ? " +unassigned" : "");
}
