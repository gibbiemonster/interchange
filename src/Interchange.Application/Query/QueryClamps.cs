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

namespace Interchange.Application.Query;

public static class QueryClamps
{
    public const int MaxRadiusMeters = 2000;
    public const int MaxLimit = 50;
    internal static readonly TimeSpan MaxWindow = TimeSpan.FromHours(6);
    public static readonly TimeSpan DefaultWindow = TimeSpan.FromHours(1);

    public static int Radius(int meters) => Math.Clamp(meters, 1, MaxRadiusMeters);

    public static int Limit(int limit) => Math.Clamp(limit, 1, MaxLimit);

    public const int MaxSearchLength = 64;

    public static string SearchText(string? text)
    {
        var trimmed = (text ?? "").Trim();
        if (trimmed.Length <= MaxSearchLength) return trimmed;
        var cut = char.IsHighSurrogate(trimmed[MaxSearchLength - 1]) ? MaxSearchLength - 1 : MaxSearchLength;
        return trimmed[..cut].TrimEnd();
    }

    public static TimeSpan Window(TimeSpan window) =>
        window <= TimeSpan.Zero ? DefaultWindow : window > MaxWindow ? MaxWindow : window;
}
