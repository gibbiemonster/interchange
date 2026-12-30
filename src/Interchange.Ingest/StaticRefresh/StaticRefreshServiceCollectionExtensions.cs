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

namespace Interchange.Ingest.StaticRefresh;

internal static class StaticRefreshServiceCollectionExtensions
{
    public static IServiceCollection AddInterchangeStaticRefresh(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<StaticRefreshOptions>()
            .Bind(configuration.GetSection(StaticRefreshOptions.Section))
            .Validate(o => o.MaxConcurrentImports >= 1 && o.RereadInterval > TimeSpan.Zero && o.ChangeDebounce >= TimeSpan.Zero
                           && o.BusyRetryDelay > TimeSpan.Zero && o.RequestPollInterval > TimeSpan.Zero && o.MaxRequestAttempts >= 1,
                $"Fix invalid {StaticRefreshOptions.Section} settings.")
            .ValidateOnStart();
        services.TryAddSingleton<StaticRefreshMetrics>();
        services.TryAddSingleton<ImportSlots>();
        services.TryAddTransient<FeedChangeNotices>();
        services.TryAddScoped<RequestingActor>();
        services.Replace(ServiceDescriptor.Scoped<ICurrentActor>(sp => sp.GetRequiredService<RequestingActor>()));
        services.AddSingleton<StaticRefreshService>();
        services.AddHostedService(sp => sp.GetRequiredService<StaticRefreshService>());
        services.AddSingleton<StaticImportRequestService>();
        services.AddHostedService(sp => sp.GetRequiredService<StaticImportRequestService>());
        return services;
    }
}
