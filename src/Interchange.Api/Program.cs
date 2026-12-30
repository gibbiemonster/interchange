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

using Microsoft.Extensions.Options;
using Interchange.Extensions;
using Interchange.Api.GraphQL;
using Interchange.Api.Public;
using Interchange.Api.Realtime;
using Interchange.Api.Security;
using Interchange.Application;
using Interchange.Infrastructure;
using Interchange.Infrastructure.Telemetry;
using Interchange.Infrastructure.Web;

var builder = WebApplication.CreateBuilder(args);

InterchangeConnections.RequirePostgres(builder.Configuration, "Interchange.Api");

builder.AddInterchangeTelemetry("interchange-api");
builder.Services.AddInterchangeApplication();
builder.Services.AddInterchangeInfrastructure(builder.Configuration);
builder.Services.AddInterchangeQuirks();
builder.Services.AddPerRequestRealtimeGeneration();
builder.Services.AddScoped<RequestTime>();
builder.Services.AddInterchangeApiSecurity(builder.Configuration, builder.Environment);
builder.Services.AddInterchangeGraphQL();
builder.Services.AddPublicFeeds();

var app = builder.Build();
app.UseInterchangeForwardedHeaders(app.Configuration);

var apiOptions = app.Services.GetRequiredService<IOptions<ApiOptions>>().Value;
if (apiOptions.AllowAnonymous && !app.Environment.IsDevelopment())
    app.Logger.LogWarning("Ignore Interchange:Api:AllowAnonymous outside Development. Every /graphql request needs an API key.");

app.MapGet("/healthz", () => Results.Ok(new { status = "ok" }));

app.UseMiddleware<ApiKeyMiddleware>();
app.UseCors();
app.UseRateLimiter();
app.MapGraphQL().RequireRateLimiting(ApiSecurityExtensions.RateLimitPolicy);
app.MapTripUpdates();
app.MapPublicFeeds();

app.Run();

public partial class Program;
