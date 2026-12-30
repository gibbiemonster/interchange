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
using Interchange.Application;

namespace Interchange.Infrastructure.Postgres;

internal static class PostgresInfrastructure
{
    public static IServiceCollection AddInterchangePostgres(this IServiceCollection services, string connectionString)
    {
        services.AddInterchangeDataSource(connectionString);
        services.TryAddScoped<ICurrentActor, SystemActorAccessor>();
        services.AddScoped<UnitOfWork>();
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<UnitOfWork>());
        services.AddSingleton<IConcurrencyTokens, ConcurrencyTokenAccess>();
        return services;
    }
}
