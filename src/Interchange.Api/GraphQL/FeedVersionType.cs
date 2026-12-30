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

namespace Interchange.Api.GraphQL;

internal sealed class FeedVersionType : ObjectType<FeedVersionModel>
{
    protected override void Configure(IObjectTypeDescriptor<FeedVersionModel> d)
    {
        d.Name("FeedVersion");
        d.Description("Get one imported release of a feed's schedule.");
        d.BindFieldsExplicitly();
        d.Field(m => m.ActivatedAt).Description("Get when this version went into use.").Type<DateTimeType>();
        d.Field(m => m.ServiceStartDate).Description("Get the first service day the schedule covers, or null if the feed does not say.").Type<DateType>();
        d.Field(m => m.ArchiveSha256).Description("Get the SHA-256 of the GTFS archive it was imported from, to tell whether another copy is the same one.").Type<StringType>();
        d.Field(m => m.ServiceEndDate).Description("Get the last service day the schedule covers, or null if the feed does not say.").Type<DateType>();
    }
}
