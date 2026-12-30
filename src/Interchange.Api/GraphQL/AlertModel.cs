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

using Interchange.Domain.Realtime;
using Interchange.Domain.Registry;

namespace Interchange.Api.GraphQL;

internal sealed class AlertModel(FeedSlug feed, RtAlert alert, TimeZoneInfo zone)
{
    public FeedSlug Feed { get; } = feed;
    public RtAlert Alert { get; } = alert;
    public string InternalId => NodeIds.Internal(Feed, Alert.Id);
    public RtAlertCause Cause => Alert.Cause;
    public RtAlertEffect Effect => Alert.Effect;
    public RtAlertSeverity Severity => Alert.Severity;

    public IReadOnlyList<TranslationModel> HeaderTranslations => Translations(Alert.HeaderText);
    public IReadOnlyList<TranslationModel> DescriptionTranslations => Translations(Alert.DescriptionText);

    public IReadOnlyList<TimeRangeModel> ActivePeriods =>
        [.. Alert.ActivePeriods.Select(p => new TimeRangeModel(FeedTime.Local(p.Start, zone), FeedTime.Local(p.End, zone)))];

    public IReadOnlyList<InformedEntityModel> InformedEntities =>
        [.. Alert.InformedEntities.Select(e => new InformedEntityModel(Feed, e.RouteId, e.RouteType, e.DirectionId, e.Trip, e.StopId))];

    private static IReadOnlyList<TranslationModel> Translations(RtTranslatedString? text) =>
        text is null ? [] : [.. text.Translations.Select(t => new TranslationModel(t.Text, t.Language))];
}
