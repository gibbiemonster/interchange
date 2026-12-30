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

using Interchange.Extensions;
using Interchange.Application;
using Interchange.Infrastructure;
using Interchange.Infrastructure.Redis;
using Interchange.Infrastructure.Telemetry;
using Interchange.Ingest.Realtime;
using Interchange.Ingest.StaticRefresh;

namespace Interchange.Ingest;

internal static class Program
{
    public static void Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.AddInterchangeTelemetry("interchange-ingest");
        builder.Services.AddInterchangeApplication();
        builder.Services.AddInterchangeInfrastructure(builder.Configuration);
        builder.Services.AddInterchangeQuirks();

        InterchangeConnections.RequirePostgres(builder.Configuration, "Interchange.Ingest");
        if (!builder.Services.HasInterchangeRedis())
            throw new InvalidOperationException("Set ConnectionStrings:Redis or INTERCHANGE_REDIS for Interchange.Ingest.");

        builder.Services.AddInterchangeRealtimeIngest(builder.Configuration);
        builder.Services.AddInterchangeStaticRefresh(builder.Configuration);
        builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(30));
        builder.Build().Run();
    }
}
