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

using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Interchange.Infrastructure.Postgres;

internal static class PostgresNotifications
{
    private static readonly TimeSpan KeepAlive = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(2);

    public static async IAsyncEnumerable<string> ListenAsync(
        NpgsqlDataSource dataSource, string channel, ILogger logger, [EnumeratorCancellation] CancellationToken ct)
    {
        var payloads = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });
        var pump = PumpAsync(dataSource, channel, logger, payloads.Writer, ct);
        try
        {
            while (await payloads.Reader.WaitToReadAsync(ct).ConfigureAwait(false))
            {
                while (payloads.Reader.TryRead(out var payload)) yield return payload;
            }
        }
        finally
        {
            try { await pump.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
    }

    private static async Task PumpAsync(
        NpgsqlDataSource dataSource, string channel, ILogger logger, ChannelWriter<string> writer, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    await using var connection = await dataSource.OpenConnectionAsync(ct);
                    connection.Notification += (_, e) =>
                    {
                        if (e.Channel == channel) writer.TryWrite(e.Payload);
                    };
                    await using (var listen = new NpgsqlCommand($"LISTEN {channel}", connection))
                        await listen.ExecuteNonQueryAsync(ct);
                    logger.LogInformation("Listen on {Channel}", channel);

                    while (!ct.IsCancellationRequested)
                    {
                        if (await connection.WaitAsync(KeepAlive, ct)) continue;
                        await using var probe = new NpgsqlCommand("SELECT 1", connection);
                        await probe.ExecuteScalarAsync(ct);
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Reconnect the {Channel} listener in {Delay} after losing its connection", channel, ReconnectDelay);
                    try { await Task.Delay(ReconnectDelay, ct); }
                    catch (OperationCanceledException) { break; }
                }
            }
        }
        finally
        {
            writer.TryComplete();
        }
    }
}
