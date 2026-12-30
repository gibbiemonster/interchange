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

namespace Interchange.Domain.Schedule;

public sealed record VersionMetadata
{
    public string? Timezone { get; }
    public DateOnly? FeedStartDate { get; }
    public DateOnly? FeedEndDate { get; }
    public DateOnly? ServiceStartDate { get; }
    public DateOnly? ServiceEndDate { get; }

    public VersionMetadata(string? timezone, DateOnly? feedStartDate, DateOnly? feedEndDate, DateOnly? serviceStartDate, DateOnly? serviceEndDate)
    {
        if (feedStartDate > feedEndDate) throw new DomainException($"Set feed start {feedStartDate} on or before feed end {feedEndDate}.");
        if (serviceStartDate > serviceEndDate) throw new DomainException($"Set service start {serviceStartDate} on or before service end {serviceEndDate}.");
        Timezone = string.IsNullOrWhiteSpace(timezone) ? null : timezone.Trim();
        FeedStartDate = feedStartDate;
        FeedEndDate = feedEndDate;
        ServiceStartDate = serviceStartDate;
        ServiceEndDate = serviceEndDate;
    }
}
