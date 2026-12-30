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

namespace Interchange.Domain.SharedKernel;

public abstract class AggregateRoot<TId>
    where TId : struct, IEquatable<TId>
{
    private readonly List<IDomainEvent> _events = [];

    public TId Id { get; private set; }

    internal bool HasId => !Id.Equals(default);

    internal IReadOnlyList<IDomainEvent> PendingEvents => _events;

    protected AggregateRoot() { }

    protected AggregateRoot(TId id) => Id = id;

    [EditorBrowsable(EditorBrowsableState.Never)]
    public void AssignId(TId id)
    {
        if (id.Equals(default)) throw new DomainException($"{GetType().Name}: assign a non-empty id.");
        if (HasId) throw new DomainException($"Do not reassign {GetType().Name}: it already has id {Id}.");
        Id = id;
    }

    public IReadOnlyList<IDomainEvent> PullEvents()
    {
        var events = _events.ToArray();
        _events.Clear();
        return events;
    }

    protected void Raise(IDomainEvent domainEvent) => _events.Add(domainEvent);
}
