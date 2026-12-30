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

using System.Text;

namespace Interchange.Domain.Schedule.Maps;

/// <summary>Google's polyline format, to five decimal places (about a meter): each point as its distance from the one before.</summary>
public static class EncodedPolyline
{
    public static string Encode(IReadOnlyList<MapPoint> path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var text = new StringBuilder(path.Count * 6);
        var (lat, lon) = (0L, 0L);
        foreach (var point in path)
        {
            var (nextLat, nextLon) = (Round(point.Lat), Round(point.Lon));
            Append(text, nextLat - lat);
            Append(text, nextLon - lon);
            (lat, lon) = (nextLat, nextLon);
        }
        return text.ToString();
    }

    private static long Round(double degrees) => (long)Math.Round(degrees * 1e5, MidpointRounding.AwayFromZero);

    private static void Append(StringBuilder text, long value)
    {
        var bits = value < 0 ? ~(value << 1) : value << 1;
        for (; bits >= 0x20; bits >>= 5) text.Append((char)((0x20 | (bits & 0x1F)) + 63));
        text.Append((char)(bits + 63));
    }
}
