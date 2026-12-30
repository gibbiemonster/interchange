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

using Google.Cloud.Storage.V1;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Interchange.Application.Schedule;
using Interchange.Infrastructure.Web;

namespace Interchange.Infrastructure.Schedule;

internal static class ScheduleInfrastructure
{
    public static IServiceCollection AddInterchangeGtfsSpecAndArchive(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton<IGtfsSpecProvider, EmbeddedGtfsSpecProvider>();
        services.TryAddSingleton(_ => GtfsStorageManifest.Embedded);
        services.TryAddSingleton(_ => ContentStore(configuration.GetSection("Interchange:FeedArchive")));
        return services;
    }

    public static IServiceCollection AddInterchangeScheduleInfrastructure(
        this IServiceCollection services, IConfiguration configuration, bool redisConfigured)
    {
        services.AddScoped<IFeedVersionRepository, FeedVersionRepository>();
        services.AddScoped<IImportIssueRepository, ImportIssueRepository>();
        services.AddSingleton<IGtfsBulkLoader, NpgsqlGtfsBulkLoader>();
        services.AddSingleton<IScheduleStore, NpgsqlScheduleStore>();

        services.AddSingleton<NpgsqlServiceCalendarReader>();
        if (redisConfigured) services.AddSingleton<IServiceCalendarCache, RedisServiceCalendarCache>();
        else services.AddSingleton<IServiceCalendarCache, InMemoryServiceCalendarCache>();

        services.TryAddSingleton(StaticFetchOptions.From(configuration));
        services.TryAddSingleton<IStaticFetchStateStore, NpgsqlStaticFetchStateStore>();
        services.TryAddSingleton<IFeedImportLock, NpgsqlFeedImportLock>();
        services.TryAddSingleton<IStaticImportQueue, NpgsqlStaticImportQueue>();

        services.AddHttpClient<IStaticFeedFetcher, HttpStaticFeedFetcher>(HttpStaticFeedFetcher.HttpClientName, (sp, client) =>
            {
                client.Timeout = sp.GetRequiredService<StaticFetchOptions>().Timeout + TimeSpan.FromSeconds(30);
                OutboundUserAgent.Apply(client, sp.GetRequiredService<IConfiguration>());
            })
            .RemoveAllLoggers();
        return services;
    }

    private static IContentStore ContentStore(IConfiguration archive)
    {
        var directory = archive["Directory"] is { Length: > 0 } configured ? configured : FileSystemContentStore.DefaultRoot;
        if (archive["Bucket"] is not { Length: > 0 } bucket) return new FileSystemContentStore(directory);
        var prefix = archive["Prefix"] ?? GcsContentStore.DefaultPrefix;
        return new GcsContentStore(StorageClient.Create(), bucket, prefix, directory);
    }
}
