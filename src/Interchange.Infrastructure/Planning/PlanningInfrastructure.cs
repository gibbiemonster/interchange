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

using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Interchange.Application.Query;
using Interchange.Infrastructure.Web;

namespace Interchange.Infrastructure.Planning;

internal static class PlanningInfrastructure
{
    public static IServiceCollection AddInterchangePlanningInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(MotisOptions.From(configuration));
        // The client's own logs would record each address asked for, which says where riders are.
        services.AddHttpClient<ITripRouter, MotisRouter>((sp, client) =>
            {
                client.Timeout = MotisRouter.Timeout;
                OutboundUserAgent.Apply(client, sp.GetRequiredService<IConfiguration>());
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All })
            .RemoveAllLoggers();
        return services;
    }
}
