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

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Interchange.Infrastructure.Access;
using Interchange.Infrastructure.Admin;
using Interchange.Infrastructure.Postgres;
using Interchange.Infrastructure.Query;
using Interchange.Infrastructure.Realtime;
using Interchange.Infrastructure.Redis;
using Interchange.Infrastructure.Registry;
using Interchange.Infrastructure.Planning;
using Interchange.Infrastructure.Schedule;

namespace Interchange.Infrastructure;

public static class DependencyInjection
{
    public const string SharedRealtimeReader = "interchange:shared-realtime-reader";

    public static IServiceCollection AddInterchangeInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddInterchangeGtfsSpecAndArchive(configuration);

        if (InterchangeConnections.Redis(configuration) is { } redisConnectionString) services.AddInterchangeRedis(redisConnectionString);
        var redisConfigured = services.HasInterchangeRedis();

        if (InterchangeConnections.Postgres(configuration) is not { } connectionString) return services;

        services.AddInterchangePostgres(connectionString);
        services.AddInterchangeRegistryInfrastructure();
        services.AddInterchangeScheduleInfrastructure(configuration, redisConfigured);
        services.AddInterchangeRealtimeInfrastructure(redisConfigured);
        services.AddInterchangeAccessInfrastructure();
        services.AddInterchangeQueryInfrastructure(configuration, redisConfigured);
        services.AddInterchangePlanningInfrastructure(configuration);
        services.AddInterchangeAdminInfrastructure();
        return services;
    }
}
