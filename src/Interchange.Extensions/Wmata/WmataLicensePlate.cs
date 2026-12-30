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

using System.Globalization;

namespace Interchange.Extensions.Wmata;

internal static class WmataLicensePlate
{
    public static bool TryParse(string? plate, out IReadOnlyList<string> cars, out int declared)
    {
        cars = [];
        declared = 0;
        if (string.IsNullOrWhiteSpace(plate)) return false;
        var underscore = plate.IndexOf('_', StringComparison.Ordinal);
        if (underscore <= 0
            || !int.TryParse(plate.AsSpan(0, underscore), NumberStyles.None, CultureInfo.InvariantCulture, out declared))
            return false;

        var list = new List<string>();
        foreach (var pair in plate[(underscore + 1)..].Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        foreach (var car in pair.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!car.All(char.IsAsciiDigit)) return false;
            list.Add(car);
        }
        cars = list;
        return true;
    }
}
