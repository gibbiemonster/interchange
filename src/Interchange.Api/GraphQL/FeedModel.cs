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

using Interchange.Application.Registry;

namespace Interchange.Api.GraphQL;

internal sealed class FeedModel(FeedSummaryRow row, TimeZoneInfo zone)
{
    public FeedSummaryRow Row { get; } = row;
    public TimeZoneInfo Zone { get; } = zone;
    public string InternalId => Row.Slug.Value;
    public string Slug => Row.Slug.Value;
    public string Name => Row.Name;
    public string? Timezone => Row.Timezone;

    public FeedVersionModel? ActiveVersion => Row.ActiveVersionId is not null
        ? new FeedVersionModel(FeedTime.Local(Row.ActiveVersionActivatedAt, Zone), Row.ServiceStartDate, Row.ServiceEndDate, Row.ActiveArchive)
        : null;
}
