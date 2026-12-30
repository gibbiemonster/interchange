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
using Microsoft.Extensions.DependencyInjection.Extensions;
using Interchange.Application.Realtime;
using Interchange.Infrastructure.Web;

namespace Interchange.Infrastructure.Realtime;

internal static class RealtimeInfrastructure
{
    public static IServiceCollection AddInterchangeRealtimeInfrastructure(this IServiceCollection services, bool redisConfigured)
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IRealtimeAdapter, GtfsRtAdapter>());
        services.TryAddSingleton<IStopPatternProvider, NpgsqlStopPatternProvider>();
        services.TryAddSingleton<IRealtimePollLog, NpgsqlRealtimePollLog>();

        services.AddHttpClient<IRealtimeFetcher, HttpRealtimeFetcher>(HttpRealtimeFetcher.HttpClientName, (sp, client) =>
            {
                client.Timeout = HttpRealtimeFetcher.TransportTimeout;
                client.MaxResponseContentBufferSize = HttpRealtimeFetcher.MaxResponseBytes;
                OutboundUserAgent.Apply(client, sp.GetRequiredService<IConfiguration>());
            })
            // Trafiklab answers 406 to anyone who doesn't accept gzip, and everyone else's files get smaller.
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All })
            .RemoveAllLoggers();

        if (redisConfigured)
        {
            services.TryAddSingleton<IRealtimePublisher, RedisRealtimePublisher>();
            services.TryAddKeyedSingleton<IRealtimeReader, RedisRealtimeReader>(DependencyInjection.SharedRealtimeReader);
            services.TryAddSingleton<IFeedLease, RedisFeedLease>();
            services.TryAddSingleton<ITripUpdateFeed, RedisTripUpdateFeed>();
        }
        else
        {
            services.TryAddSingleton<ITripUpdateFeed, NullTripUpdateFeed>();
            services.TryAddKeyedSingleton<IRealtimeReader, NullRealtimeReader>(DependencyInjection.SharedRealtimeReader);
        }
        services.TryAddSingleton(sp => sp.GetRequiredKeyedService<IRealtimeReader>(DependencyInjection.SharedRealtimeReader));
        return services;
    }
}
