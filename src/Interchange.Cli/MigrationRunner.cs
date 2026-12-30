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

using System.Net.Sockets;
using DbUp;
using Npgsql;

namespace Interchange.Cli;

internal static class MigrationRunner
{
    public static readonly TimeSpan DefaultConnectTimeout = TimeSpan.FromSeconds(60);

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);

    public static void Run(string connectionString) => Run(connectionString, DefaultConnectTimeout);

    public static void Run(string connectionString, TimeSpan connectTimeout)
    {
        using (var conn = OpenWithRetry(connectionString, connectTimeout))
        {
            using var cmd = new NpgsqlCommand("CREATE SCHEMA IF NOT EXISTS transit", conn);
            cmd.ExecuteNonQuery();

            using var rename = new NpgsqlCommand(
                """
                DO $$
                BEGIN
                    IF to_regclass('transit.schema_versions') IS NOT NULL THEN
                        UPDATE transit.schema_versions
                        SET scriptname = 'Interchange.Migrator.' || substr(scriptname, length('Transit.Migrator.') + 1)
                        WHERE scriptname LIKE 'Transit.Migrator.%';
                    END IF;
                END $$
                """, conn);
            rename.ExecuteNonQuery();
        }

        var upgrader = DeployChanges.To
            .PostgresqlDatabase(connectionString)
            .WithScriptsEmbeddedInAssembly(
                typeof(MigrationRunner).Assembly,
                name => name.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
            .JournalToPostgresqlTable("transit", "schema_versions")
            .LogToConsole()
            // Filling a new table from every imported schedule takes minutes.
            .WithExecutionTimeout(TimeSpan.FromHours(1))
            .Build();

        var result = upgrader.PerformUpgrade();
        if (!result.Successful)
            throw new InvalidOperationException("Fix the failing migration and run migrate again", result.Error);
    }

    private static NpgsqlConnection OpenWithRetry(string connectionString, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        for (var attempt = 1; ; attempt++)
        {
            var conn = new NpgsqlConnection(connectionString);
            try
            {
                conn.Open();
                return conn;
            }
            catch (Exception ex) when (IsTransient(ex) && DateTime.UtcNow + RetryDelay < deadline)
            {
                conn.Dispose();
                Console.WriteLine($"Retry in {RetryDelay.TotalSeconds:0}s: database not reachable yet (attempt {attempt}: {ex.Message})");
                Thread.Sleep(RetryDelay);
            }
            catch
            {
                conn.Dispose();
                throw;
            }
        }
    }

    private static bool IsTransient(Exception ex) => ex switch
    {
        PostgresException pg => pg.SqlState == PostgresErrorCodes.CannotConnectNow,
        NpgsqlException { InnerException: SocketException or IOException or TimeoutException } => true,
        NpgsqlException npgsql => npgsql.IsTransient,
        SocketException => true,
        _ => false,
    };
}
