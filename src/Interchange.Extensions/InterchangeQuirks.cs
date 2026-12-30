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

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Interchange.Domain.Quirks;
using Interchange.Extensions.Bart;
using Interchange.Extensions.Nyct;
using Interchange.Extensions.ValleyMetro;
using Interchange.Extensions.Wmata;

namespace Interchange.Extensions;

public static class InterchangeQuirks
{
    internal static IReadOnlyList<FeedQuirks> All { get; } = [new WmataQuirks(), new NyctQuirks(), new ValleyMetroQuirks(), new BartQuirks()];

    public static IReadOnlyList<string> Names { get; } = [.. All.Select(q => q.Name)];

    public static IServiceCollection AddInterchangeQuirks(this IServiceCollection services)
    {
        foreach (var quirks in All)
            services.TryAddEnumerable(ServiceDescriptor.Singleton(typeof(FeedQuirks), quirks));
        return services;
    }
}
