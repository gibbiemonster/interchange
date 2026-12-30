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
using Interchange.Application.Registry;

namespace Interchange.Infrastructure.Registry;

internal static class RegistryInfrastructure
{
    public static IServiceCollection AddInterchangeRegistryInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<IOrgRepository, OrgRepository>();
        services.AddScoped<IFeedRepository, FeedRepository>();
        services.AddScoped<IFeedSecretRepository, FeedSecretRepository>();
        services.AddSingleton<IFeedSecretReader, NpgsqlFeedSecretReader>();
        services.AddSingleton<IFeedCatalog, FeedCatalog>();
        services.TryAddSingleton<IFeedChangeListener, NpgsqlFeedChangeListener>();
        return services;
    }
}
