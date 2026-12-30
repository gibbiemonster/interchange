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

namespace Interchange.Infrastructure;

/// <summary>Where the database and Redis are. Every program asks here, so they can't come to look in different places.</summary>
public static class InterchangeConnections
{
    public static string? Postgres(IConfiguration configuration) =>
        Setting(configuration.GetConnectionString("Interchange")) ?? Setting(configuration["INTERCHANGE_DB"]);

    public static string? Redis(IConfiguration configuration) =>
        Setting(configuration.GetConnectionString("Redis")) ?? Setting(configuration["INTERCHANGE_REDIS"]);

    public static void RequirePostgres(IConfiguration configuration, string program)
    {
        if (Postgres(configuration) is null)
            throw new InvalidOperationException($"Set ConnectionStrings:Interchange (or INTERCHANGE_DB) for {program}.");
    }

    private static string? Setting(string? value) => string.IsNullOrEmpty(value) ? null : value;
}
