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

using Microsoft.Extensions.DependencyInjection.Extensions;
using Interchange.Application;

namespace Interchange.Ingest.Realtime;

internal static class RealtimeIngestServiceCollectionExtensions
{
    public static IServiceCollection AddInterchangeRealtimeIngest(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RealtimeIngestOptions>()
            .Bind(configuration.GetSection(RealtimeIngestOptions.Section))
            .Validate(o => o.RereadInterval > TimeSpan.Zero && o.ChangeDebounce >= TimeSpan.Zero && o.MaxPollTimeout > TimeSpan.Zero
                           && o.MinLeaseTtl > TimeSpan.Zero && o.BackoffBase > TimeSpan.Zero && o.BackoffCap >= o.BackoffBase
                           && o.WarmUpConcurrency > 0,
                $"Fix invalid {RealtimeIngestOptions.Section} settings.")
            .ValidateOnStart();
        services.AddInterchangeRealtimePolling();
        services.TryAddSingleton<RealtimeIngestMetrics>();
        services.TryAddTransient<FeedChangeNotices>();
        services.TryAddSingleton<TimetableWarmUp>();
        services.TryAddSingleton<FeedPollLoopFactory>();
        services.AddSingleton<RealtimePollingService>();
        services.AddHostedService(sp => sp.GetRequiredService<RealtimePollingService>());
        return services;
    }
}
