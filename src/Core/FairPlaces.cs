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

    /// <summary>Difference of both ways as a share of their sum. With 0.2 one way may be half as long again as the other one.</summary>
    private const float MostLead = 0.2f;
    private const float UnfairWeight = 4;
    private const float NarrowWeight = 2.5f;
    private const float LeastOpen = 0.5f;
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
            if (!ways.All(float.IsFinite) || grid.FreeShare(place, radius) is var share && share < LeastOpen)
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
