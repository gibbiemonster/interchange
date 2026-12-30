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

using System.Text.RegularExpressions;
using Interchange.Domain.SharedKernel;

namespace Interchange.Domain.Registry;

public enum FeedAuthKind
{
    None,

    Header,

    QueryParameter,

    TimestampedHash,
}

public sealed partial record FeedAuth
{
    public FeedAuthKind Kind { get; }

    public string? Name { get; }

    public string? SecretName { get; }

    private FeedAuth(FeedAuthKind kind, string? name, string? secretName)
    {
        Kind = kind;
        Name = name;
        SecretName = secretName;
    }

    public static FeedAuth None { get; } = new(FeedAuthKind.None, null, null);

    public static FeedAuth Header(string headerName, string secretName) =>
        new(FeedAuthKind.Header, RequireName(headerName, "header name"), RequireSecretName(secretName));

    public static FeedAuth QueryParameter(string parameterName, string secretName) =>
        new(FeedAuthKind.QueryParameter, RequireName(parameterName, "query parameter name"), RequireSecretName(secretName));

    public static FeedAuth TimestampedHash(string parameterName, string secretName) =>
        new(FeedAuthKind.TimestampedHash, RequireName(parameterName, "query parameter name"), RequireSecretName(secretName));

    public override string ToString() => Kind switch
    {
        FeedAuthKind.Header => $"header {Name} from secret '{SecretName}'",
        FeedAuthKind.QueryParameter => $"query parameter {Name} from secret '{SecretName}'",
        FeedAuthKind.TimestampedHash => $"query parameter {Name} as a timestamped hash of secret '{SecretName}'",
        _ => "none",
    };

    private static string RequireName(string name, string what) =>
        string.IsNullOrWhiteSpace(name) ? throw new DomainException($"Provide {what}.") : name.Trim();

    internal static string RequireSecretName(string secretName)
    {
        if (string.IsNullOrWhiteSpace(secretName)) throw new DomainException("Provide a secret name.");
        var trimmed = secretName.Trim();
        if (!SecretNamePattern().IsMatch(trimmed))
            throw new DomainException($"Use only letters, digits, '_', '.' and '-' in secret name '{trimmed}'.");
        return trimmed;
    }

    [GeneratedRegex("^[A-Za-z0-9_.-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex SecretNamePattern();
}
