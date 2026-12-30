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

using Interchange.Application.Schedule;
using Interchange.Domain.Schedule.Import;

namespace Interchange.Infrastructure.Schedule;

internal sealed class EmbeddedGtfsSpecProvider : IGtfsSpecProvider
{
    private const string ResourceName = "Interchange.Infrastructure.gtfs-spec.json";

    private static readonly Lazy<GtfsSpec> Loaded = new(() => GtfsSpec.FromJson(ReadEmbeddedJson()));

    public GtfsSpec Spec => Loaded.Value;

    internal static string ReadEmbeddedJson()
    {
        using var stream = typeof(EmbeddedGtfsSpecProvider).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embed the GTFS spec resource '{ResourceName}' in the assembly.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
