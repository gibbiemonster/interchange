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

namespace Interchange.Domain.Schedule.Maps;

public readonly record struct MapPoint(double Lat, double Lon);

/// <summary>Where a route runs between two neighbouring stations. Every route between them has the same path.</summary>
public sealed record MapSegment(string RouteId, string From, string To, int Trips, IReadOnlyList<MapPoint> Path);

/// <summary>A line as it's drawn: one path, or more where it branches.</summary>
public sealed record MapLine(string Key, IReadOnlyList<IReadOnlyList<MapPoint>> Paths);

public sealed record MapStation(string StopId, MapPoint At, IReadOnlyList<string> LineKeys);

/// <summary>Joins segments into lines, so that lines on shared track run through exactly the same points.</summary>
public sealed record LineMap(IReadOnlyList<MapLine> Lines, IReadOnlyList<MapStation> Stations)
{
    /// <summary>Less of a line's service than this is a detour or a run to the depot, and would draw a branch riders never see.</summary>
    private const double RareShare = 0.02;

    /// <summary>How much longer the way through local stations may be than the express track past them.</summary>
    private const double ExpressSlack = 1.05;

    /// <summary>How far from the express track the local stations it passes may be, in meters.</summary>
    private const double ExpressReach = 120;

    /// <param name="segments">Of one feed version.</param>
    /// <param name="lineKeyOf">The line a route belongs to. Lines come out in the order their first route goes in.</param>
    public static LineMap Build(IReadOnlyCollection<MapSegment> segments, Func<string, string> lineKeyOf)
    {
        ArgumentNullException.ThrowIfNull(segments);
        ArgumentNullException.ThrowIfNull(lineKeyOf);
        var hops = segments
            .GroupBy(s => (Key: lineKeyOf(s.RouteId), Pair: new Pair(s.From, s.To)))
            .Select(g => (g.Key.Key, g.Key.Pair, Trips: g.Sum(s => (long)s.Trips)))
            .GroupBy(h => h.Key, StringComparer.Ordinal)
            .Select(line => (Key: line.Key, Pairs: Usual([.. line.Select(h => (h.Pair, h.Trips))])))
            .ToArray();
        var used = hops.SelectMany(l => l.Pairs).ToHashSet();
        var paths = segments.Where(s => used.Contains(new Pair(s.From, s.To)))
            .GroupBy(s => new Pair(s.From, s.To))
            .ToDictionary(g => g.Key, g => g.First().Path);
        var track = Track.Lay(paths);

        var lines = hops
            .Select(l => new MapLine(l.Key, Join([.. l.Pairs.SelectMany(track.Through).Distinct()], paths)))
            .ToArray();
        var stations = hops
            .SelectMany(l => l.Pairs.SelectMany(p => new[] { p.From, p.To }).Distinct(StringComparer.Ordinal).Select(stop => (Stop: stop, l.Key)))
            .GroupBy(s => s.Stop, s => s.Key, StringComparer.Ordinal)
            .Select(g => new MapStation(g.Key, track.At(g.Key), [.. g]))
            .OrderBy(s => s.StopId, StringComparer.Ordinal)
            .ToArray();
        return new LineMap(lines, stations);
    }

    private static IReadOnlyList<Pair> Usual(IReadOnlyList<(Pair Pair, long Trips)> hops)
    {
        var enough = hops.Max(h => h.Trips) * RareShare;
        return [.. hops.Where(h => h.Trips >= enough).Select(h => h.Pair).OrderBy(p => p.From, StringComparer.Ordinal).ThenBy(p => p.To, StringComparer.Ordinal)];
    }

    /// <summary>Walks the segments end to end, starting where the line does, into as few paths as it takes.</summary>
    private static List<IReadOnlyList<MapPoint>> Join(IReadOnlyList<Pair> pairs, IReadOnlyDictionary<Pair, IReadOnlyList<MapPoint>> paths)
    {
        var left = new SortedDictionary<string, List<Pair>>(StringComparer.Ordinal);
        foreach (var pair in pairs)
        {
            foreach (var stop in new[] { pair.From, pair.To })
            {
                if (!left.TryGetValue(stop, out var here)) left[stop] = here = [];
                here.Add(pair);
            }
        }

        var joined = new List<IReadOnlyList<MapPoint>>();
        // An odd number of ways out means a path has to start or end here.
        while ((left.FirstOrDefault(s => s.Value.Count % 2 == 1).Key ?? left.FirstOrDefault(s => s.Value.Count > 0).Key) is { } start)
        {
            var points = new List<MapPoint>();
            for (var stop = start; left[stop].Count > 0;)
            {
                var pair = left[stop][0];
                var next = pair.From == stop ? pair.To : pair.From;
                left[stop].Remove(pair);
                left[next].Remove(pair);
                var path = pair.From == stop ? paths[pair] : paths[pair].Reverse();
                points.AddRange(points.Count == 0 ? path : path.Skip(1));
                stop = next;
            }
            joined.Add(points);
        }
        return joined;
    }

    /// <summary>Two stations, whichever way round.</summary>
    private readonly record struct Pair
    {
        public Pair(string a, string b) => (From, To) = string.CompareOrdinal(a, b) <= 0 ? (a, b) : (b, a);

        public string From { get; }
        public string To { get; }
    }

    /// <summary>
    /// Express trains skip stations, so their segments run past others'. Where local segments go the same way, the express is drawn along
    /// them and shares their points.
    /// </summary>
    private sealed class Track
    {
        private readonly Dictionary<string, MapPoint> _stations = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<(string Next, double Length)>> _local = new(StringComparer.Ordinal);
        private readonly Dictionary<Pair, IReadOnlyList<Pair>> _express = [];

        public static Track Lay(IReadOnlyDictionary<Pair, IReadOnlyList<MapPoint>> paths)
        {
            var track = new Track();
            foreach (var (pair, path) in paths)
            {
                track._stations.TryAdd(pair.From, path[0]);
                track._stations.TryAdd(pair.To, path[^1]);
            }
            // Shortest first, so the local stretches are down before any express that runs along them.
            foreach (var (pair, path, length) in paths.Select(p => (p.Key, p.Value, Length: Flat.Length(p.Value)))
                         .OrderBy(p => p.Length).ThenBy(p => p.Key.From, StringComparer.Ordinal).ThenBy(p => p.Key.To, StringComparer.Ordinal))
            {
                if (track.Along(pair, path, length) is { } way) track._express[pair] = way;
                else track.Add(pair, length);
            }
            return track;
        }

        public MapPoint At(string stop) => _stations[stop];

        public IEnumerable<Pair> Through(Pair pair) => _express.TryGetValue(pair, out var way) ? way : [pair];

        private void Add(Pair pair, double length)
        {
            foreach (var (stop, next) in new[] { (pair.From, pair.To), (pair.To, pair.From) })
            {
                if (!_local.TryGetValue(stop, out var ways)) _local[stop] = ways = [];
                ways.Add((next, length));
            }
        }

        /// <summary>The shortest way over local segments, staying beside the express track. Null when there's none about as short.</summary>
        private IReadOnlyList<Pair>? Along(Pair pair, IReadOnlyList<MapPoint> path, double length)
        {
            var farthest = length * ExpressSlack + ExpressReach;
            var best = new Dictionary<string, (double Length, string? From)>(StringComparer.Ordinal) { [pair.From] = (0, null) };
            var queue = new PriorityQueue<string, double>();
            queue.Enqueue(pair.From, 0);
            while (queue.TryDequeue(out var stop, out var reached))
            {
                if (stop == pair.To) break;
                if (reached > best[stop].Length || !_local.TryGetValue(stop, out var ways)) continue;
                foreach (var (next, step) in ways)
                {
                    var total = reached + step;
                    if (total > farthest || (best.TryGetValue(next, out var known) && known.Length <= total)) continue;
                    if (next != pair.To && Flat.Distance(_stations[next], path) > ExpressReach) continue;
                    best[next] = (total, stop);
                    queue.Enqueue(next, total);
                }
            }
            if (!best.TryGetValue(pair.To, out var end)) return null;

            var way = new List<Pair>();
            for (var (stop, from) = (pair.To, end.From); from is not null; (stop, from) = (from, best[from].From)) way.Add(new Pair(from, stop));
            return way;
        }
    }

    /// <summary>Good enough over the few kilometers between stations.</summary>
    private static class Flat
    {
        private const double MetersPerDegree = 111_320;

        public static double Length(IReadOnlyList<MapPoint> path)
        {
            var total = 0.0;
            for (var i = 1; i < path.Count; i++)
            {
                var (x, y) = From(path[i - 1], path[i]);
                total += Math.Sqrt(x * x + y * y);
            }
            return total;
        }

        public static double Distance(MapPoint point, IReadOnlyList<MapPoint> path)
        {
            var nearest = double.MaxValue;
            for (var i = 1; i < path.Count; i++)
            {
                var (ax, ay) = From(point, path[i - 1]);
                var (bx, by) = From(point, path[i]);
                var (dx, dy) = (bx - ax, by - ay);
                var squared = dx * dx + dy * dy;
                var along = squared > 0 ? Math.Clamp(-(ax * dx + ay * dy) / squared, 0, 1) : 0;
                var (x, y) = (ax + along * dx, ay + along * dy);
                nearest = Math.Min(nearest, Math.Sqrt(x * x + y * y));
            }
            return nearest;
        }

        private static (double X, double Y) From(MapPoint origin, MapPoint point) =>
            ((point.Lon - origin.Lon) * MetersPerDegree * Math.Cos(origin.Lat * Math.PI / 180), (point.Lat - origin.Lat) * MetersPerDegree);
    }
}
