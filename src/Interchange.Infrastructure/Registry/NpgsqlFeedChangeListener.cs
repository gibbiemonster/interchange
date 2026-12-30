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
using Microsoft.Extensions.Logging;
using Npgsql;
using Interchange.Application.Registry;
using Interchange.Domain.Registry;
using Interchange.Infrastructure.Postgres;

namespace Interchange.Infrastructure.Registry;

internal sealed class NpgsqlFeedChangeListener(NpgsqlDataSource dataSource, ILogger<NpgsqlFeedChangeListener> logger)
    : IFeedChangeListener
{
    public const string Channel = "feeds_changed";

    public async IAsyncEnumerable<FeedSlug> ListenAsync([EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var payload in PostgresNotifications.ListenAsync(dataSource, Channel, logger, ct).ConfigureAwait(false))
        {
            if (FeedSlug.TryCreate(payload, out var slug)) yield return slug;
            else logger.LogWarning("Ignore feeds_changed notification with invalid slug payload");
        }
    }
}
