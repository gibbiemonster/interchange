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

namespace Interchange.Domain.Registry;

internal static partial class SlugRules
{
    public static bool IsValid(string? value) =>
        !string.IsNullOrEmpty(value) && Shape().IsMatch(value) && !IsReserved(value);

    public static string InvalidReason(string kind, string? value) =>
        IsReserved(value)
            ? $"Choose a {kind} slug other than '{value}'; slugs of the form v<digits> are reserved for node ID format versions."
            : $"Use a {kind.ToLowerInvariant()} slug of lowercase letters, digits and dashes, not starting with a dash, got '{value}'.";

    private static bool IsReserved(string? value) => value is not null && Reserved().IsMatch(value);

    [GeneratedRegex("^[a-z0-9][a-z0-9-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex Shape();

    [GeneratedRegex("^v[0-9]+$", RegexOptions.CultureInvariant)]
    private static partial Regex Reserved();
}
