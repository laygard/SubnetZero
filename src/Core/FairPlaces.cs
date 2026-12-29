using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>
/// Finds places that both teams can fight for: with room around them and about equally far from the starting points of both sides.
/// Works on every map without any preparation.
/// </summary>
public static class FairPlaces
{
    /// <summary>Meters between two places that are looked at.</summary>
    private const float Raster = 1.5f;

    /// <summary>A side should not be able to defend a place from its starting points.</summary>
    private const float HomeMeters = 15;

    /// <summary>Wished and longest way from the starting points to the home of a team.</summary>
    private const float BaseMeters = 14;
    private const float MostBaseMeters = 22;

    /// <summary>Difference of both ways as a share of their sum. With 0.2 one way may be half as long again as the other one.</summary>
    private const float MostLead = 0.2f;
    private const float UnfairWeight = 4;
    private const float NarrowWeight = 2.5f;
    private const float HiddenWeight = 1;
    private const float RemoteWeight = 1;
    private const float HomeWeight = 1.5f;
    private const int Sources = 4;
    private const int Rays = 12;

    /// <param name="count">Highest number. A small map may have fewer.</param>
    /// <param name="apart">Meters between two of them, less if the map is too small for that.</param>
    /// <param name="radius">Meters around the place that should be open.</param>
    /// <returns>The best one comes first.</returns>
    public static IReadOnlyList<Vector3> Find(GameMap map, NavGrid grid, int count, float apart, float radius)
    {
        List<Candidate> candidates = Rate(map, grid, radius);
        var found = new List<Candidate>();
        // What one place gives to one side, the others should give back.
        float lead = 0;
        // Rather fewer places than two that lie side by side.
        for (float distance = apart; found.Count < count && candidates.Count > 0 && distance >= MathF.Max(radius * 2, apart / 2);)
        {
            List<Candidate> free = candidates.Where(candidate => found.All(other => Vector3.Distance(other.Place, candidate.Place) >= distance)).ToList();
            if (free.Count == 0)
            {
                distance *= 0.8f;
                continue;
            }

            Candidate best = free.MinBy(candidate => candidate.Cost + (MathF.Abs(lead + candidate.Lead) * UnfairWeight / 2))!;
            found.Add(best);
            lead += best.Lead;
        }

        return found.Select(candidate => candidate.Place).ToList();
    }

    /// <summary>A home for each of two teams: open, close to the starting points of this side and far away from the other one.</summary>
    public static IReadOnlyList<Vector3> FindBases(GameMap map, NavGrid grid, float radius)
    {
        (List<Vector3> first, List<Vector3> second) = Sides(map, grid);
        IReadOnlyList<float> fromFirst = grid.WalkingDistances(first), fromSecond = grid.WalkingDistances(second);
        var result = new List<Vector3>();
        foreach ((List<Vector3> starts, IReadOnlyList<float> own, IReadOnlyList<float> other) in new[] { (first, fromFirst, fromSecond), (second, fromSecond, fromFirst) })
        {
            (Vector3 Place, float Cost)? best = null;
            for (int i = 0; i < grid.Places.Count; i++)
            {
                Vector3 place = grid.Places[i];
                // Whoever starts should not stand on it, and not have to look for it either.
                if (own[i] is < 3 or > MostBaseMeters || !float.IsFinite(other[i]) || (starts.Count > 1 && starts.Any(start => Vector3.Distance(start, place) < 1.5f))
                    || (int)MathF.Round(place.X / NavGrid.CellSize) % 2 != 0 || (int)MathF.Round(place.Z / NavGrid.CellSize) % 2 != 0)
                {
                    continue;
                }

                float share = grid.FreeShare(place, radius);
                // Right next to the starting points nobody could ever steal anything, everybody who starts would be a guard.
                float cost = MathF.Abs(own[i] - BaseMeters) - (other[i] * 0.4f) + ((1 - share) * 25);
                if (share > 0.4f && (best is null || cost < best.Value.Cost))
                {
                    best = (place, cost);
                }
            }

            result.Add(best?.Place ?? grid.NearestPlace(starts[0]) ?? starts[0]);
        }

        return result;
    }

    /// <summary>Starting points of both sides. Without sides those around the two that are farthest apart.</summary>
    private static (List<Vector3> First, List<Vector3> Second) Sides(GameMap map, NavGrid grid)
    {
        List<List<Vector3>> groups = map.Spawns.Where(spawn => spawn.Group.Length > 0).GroupBy(spawn => spawn.Group)
            .OrderBy(group => group.Key == "defend" ? 0 : 1).Select(group => group.Select(spawn => spawn.Position).ToList()).Take(2).ToList();
        if (groups.Count == 2)
        {
            return (groups[0], groups[1]);
        }

        List<Vector3> starts = map.Spawns.Select(spawn => spawn.Position).ToList();
        Vector3 Farthest(Vector3 from)
        {
            IReadOnlyList<float> ways = grid.WalkingDistances([from]);
            Dictionary<Vector3, float> places = grid.Places.Select((place, i) => (place, ways[i])).ToDictionary(entry => entry.place, entry => entry.Item2);
            return starts.MaxBy(start => grid.NearestPlace(start) is Vector3 place && float.IsFinite(places[place]) ? places[place] : -1);
        }

        Vector3 one = Farthest(starts[0]);
        return ([one], [Farthest(one)]);
    }

    private static List<Candidate> Rate(GameMap map, NavGrid grid, float radius)
    {
        List<IReadOnlyList<float>> sides = map.Spawns.Where(spawn => spawn.Group.Length > 0).GroupBy(spawn => spawn.Group)
            .Select(group => grid.WalkingDistances(group.Select(spawn => spawn.Position))).Take(2).ToList();
        bool hasSides = sides.Count == 2;
        if (!hasSides)
        {
            // Everybody can start everywhere, so the middle of the map is fair.
            sides = Spread(map.Spawns.Select(spawn => spawn.Position).ToList()).Select(start => grid.WalkingDistances([start])).ToList();
        }

        int step = (int)(Raster / NavGrid.CellSize);
        var rated = new List<Candidate>();
        for (int i = 0; i < grid.Places.Count; i++)
        {
            Vector3 place = grid.Places[i];
            if ((int)MathF.Round(place.X / NavGrid.CellSize) % step != 0 || (int)MathF.Round(place.Z / NavGrid.CellSize) % step != 0)
            {
                continue;
            }

            float[] ways = sides.Select(side => side[i]).ToArray();
            if (!ways.All(float.IsFinite) || grid.FreeShare(place, radius) is var share && share < 0.35f)
            {
                continue;
            }

            float mean = MathF.Max(ways.Average(), 1);
            float lead = hasSides ? (ways[0] - ways[1]) / (ways[0] + ways[1] + 1) : 0;
            float unfair = hasSides ? MathF.Abs(lead) : (ways.Max() - ways.Min()) / mean / Sources;
            float home = hasSides ? MathF.Max(0, 1 - (ways.Min() / HomeMeters)) : 0;
            rated.Add(new Candidate(place, lead, mean, (unfair * UnfairWeight) + ((1 - share) * NarrowWeight) + (home * HomeWeight)));
        }

        if (rated.Count == 0)
        {
            // Nothing but narrow ways. Any place is better than none.
            return grid.Places.Where((_, i) => i % 50 == 0).Select(place => new Candidate(place, 0, 0, 0)).ToList();
        }

        List<Candidate> fair = rated.Where(candidate => MathF.Abs(candidate.Lead) <= MostLead).ToList();
        rated = fair.Count > 0 ? fair : rated;

        // Far corners are no fun for anybody. Looking around is expensive, so only the better half has to pass this test.
        float farthest = rated.Max(candidate => candidate.Way);
        return rated.Select(candidate => candidate with { Cost = candidate.Cost + (candidate.Way / farthest * RemoteWeight) })
            .OrderBy(candidate => candidate.Cost).Take((rated.Count / 2) + 1)
            .Select(candidate => candidate with { Cost = candidate.Cost + (Hidden(map, candidate.Place, radius) * HiddenWeight) }).ToList();
    }

    /// <summary>Share of the edge that cannot be seen from the middle, 0 to 1.</summary>
    private static float Hidden(GameMap map, Vector3 place, float radius)
    {
        Vector3 eye = place + new Vector3(0, 1.3f, 0);
        int blocked = Enumerable.Range(0, Rays).Count(i =>
        {
            (float sin, float cos) = MathF.SinCos(i * MathF.Tau / Rays);
            return !map.IsFreeLine(eye, new Vector3(sin, 0, cos) * radius);
        });
        return (float)blocked / Rays;
    }

    /// <summary>A few points that are far away from each other.</summary>
    private static List<Vector3> Spread(List<Vector3> points)
    {
        List<Vector3> chosen = [points[0]];
        while (chosen.Count < Math.Min(Sources, points.Count))
        {
            chosen.Add(points.MaxBy(point => chosen.Min(other => Vector3.DistanceSquared(point, other))));
        }

        return chosen;
    }

    /// <param name="Lead">How much closer the second side is, -1 to 1.</param>
    /// <param name="Way">Meters from the starting points on average.</param>
    private sealed record Candidate(Vector3 Place, float Lead, float Way, float Cost);
}
