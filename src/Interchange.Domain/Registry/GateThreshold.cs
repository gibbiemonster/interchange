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

using Interchange.Domain.SharedKernel;

namespace Interchange.Domain.Registry;

internal static class GateThreshold
{
    public static double NonNegative(double value, string name) =>
        value >= 0 ? value : throw new DomainException($"Set {name} >= 0.");

    public static long NonNegative(long value, string name) =>
        value >= 0 ? value : throw new DomainException($"Set {name} >= 0.");

    public static double Ratio(double value, string name) =>
        value is >= 0 and <= 1 ? value : throw new DomainException($"Set {name} within [0, 1].");
}
