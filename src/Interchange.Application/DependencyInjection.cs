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
using Interchange.Application.Access;
using Interchange.Application.Query;
using Interchange.Application.Realtime;
using Interchange.Application.Registry;
using Interchange.Application.Schedule;
using Interchange.Domain.Schedule.Import;

namespace Interchange.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddInterchangeApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(ImportGateOptions.Default);
        services.TryAddSingleton(ImportRecoveryOptions.Default);
        services.AddScoped<ImportStaticFeedHandler>();
        services.AddScoped<ActivateFeedVersionHandler>();
        services.AddScoped<RefreshStaticFeedHandler>();
        services.AddScoped<RetainFeedVersionsHandler>();
        services.AddScoped<ActivateWithRetentionHandler>();
        services.AddScoped<UploadStaticFeedHandler>();
        services.AddScoped<RequestStaticImportHandler>();
        services.AddScoped<RunStaticImportRequestHandler>();
        services.AddScoped<FeedCommands>();
        services.AddScoped<OrgCommands>();
        services.AddScoped<ApiClientCommands>();
        services.AddInterchangeQueryHandlers();
        return services;
    }

    public static IServiceCollection AddInterchangeRealtimePolling(this IServiceCollection services)
    {
        services.TryAddSingleton<LastGoodSnapshots>();
        services.TryAddSingleton<CandidateServiceDays>();
        services.TryAddScoped<PollFeedRealtimeHandler>();
        return services;
    }
}
