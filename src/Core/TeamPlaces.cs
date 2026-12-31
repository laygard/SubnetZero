using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>
/// Finds one open place at home for each team, for example for its flag. Works on every map without any preparation:
/// where the map has fixed sides the place lies among their starting points, otherwise both lie at opposite ends.
/// </summary>
public static class TeamPlaces
{
    /// <summary>Names of the starting points of the first and the second team.</summary>
    public static readonly string[] Groups = ["defend", "attack"];

    private const float SearchMeters = 16;

    /// <summary>What stands there should be seen from above and not stick in a ceiling.</summary>
    private const float HeadRoom = 3;

    /// <summary>Nobody should start inside of it.</summary>
    private const float FromStarts = 2.5f;
    private const float NarrowWeight = 18;
    private const float CoveredWeight = 8;
    private const float CrowdedWeight = 4;

    /// <summary>A flag does not fit below something lower, for example in a door. Such a place is only taken if there is no other.</summary>
    private const float LowRoom = 2.4f;
    private const float LowWeight = 100;

    /// <summary>A fourth of the map around an end belongs to the team there, if the map says nothing else.</summary>
    private const int ShareOfStarts = 4;

    /// <param name="radius">Meters around the place that should be open.</param>
    /// <returns>First and second team. Empty if nobody can walk on this map.</returns>
    public static IReadOnlyList<Vector3> Find(GameMap map, NavGrid grid, float radius)
    {
        if (grid.Places.Count == 0)
        {
            return [];
        }

        List<List<Vector3>> sides = Groups.Select(group => map.Spawns.Where(spawn => spawn.Group == group).Select(spawn => spawn.Position).ToList()).ToList();
        if (sides.Any(side => side.Count == 0))
        {
            sides = Ends(map, grid);
        }

        return sides.Select(side => Best(map, grid, side, radius)).ToList();
    }

    /// <summary>The starting points at both ends of the longest way through the map.</summary>
    private static List<List<Vector3>> Ends(GameMap map, NavGrid grid)
    {
        List<Vector3> starts = map.Spawns.Select(spawn => spawn.Position).ToList();
        List<int> places = starts.Select(start => IndexOf(grid, start)).ToList();
        int Farthest(IReadOnlyList<float> ways) => Enumerable.Range(0, starts.Count).MaxBy(i => float.IsFinite(ways[places[i]]) ? ways[places[i]] : -1);

        // Twice to the farthest point leads from one end to the other.
        int first = Farthest(grid.WalkingDistances([starts[0]]));
        int second = Farthest(grid.WalkingDistances([starts[first]]));
        int count = Math.Max(1, starts.Count / ShareOfStarts);
        return new[] { first, second }.Select(end =>
        {
            IReadOnlyList<float> ways = grid.WalkingDistances([starts[end]]);
            return Enumerable.Range(0, starts.Count).OrderBy(i => ways[places[i]]).Take(count).Select(i => starts[i]).ToList();
        }).ToList();
    }

    private static int IndexOf(NavGrid grid, Vector3 position)
    {
        int best = 0;
        for (int i = 1; i < grid.Places.Count; i++)
        {
            if (Vector3.DistanceSquared(grid.Places[i], position) < Vector3.DistanceSquared(grid.Places[best], position))
            {
                best = i;
            }
        }

        return best;
    }

    private static Vector3 Best(GameMap map, NavGrid grid, List<Vector3> starts, float radius)
    {
        Vector3 middle = starts.Aggregate(Vector3.Zero, (sum, start) => sum + start) / starts.Count;
        IReadOnlyList<float> ways = grid.WalkingDistances(starts);
        float Cost(Vector3 place)
        {
            float cost = Vector3.Distance(place, middle) + ((1 - grid.FreeShare(place, radius)) * NarrowWeight);
            cost += map.IsFree(new Aabb(place + new Vector3(-0.3f, 0.1f, -0.3f), place + new Vector3(0.3f, HeadRoom, 0.3f))) ? 0 : CoveredWeight;
            cost += map.IsFree(PlayerState.BoundsAt(place + new Vector3(0, 0.02f, 0), LowRoom)) ? 0 : LowWeight;
            return cost + (starts.Any(start => Vector3.Distance(start, place) < FromStarts) ? CrowdedWeight : 0);
        }

        List<Vector3> reachable = grid.Places.Where((_, i) => float.IsFinite(ways[i])).ToList();
        List<Vector3> near = reachable.Where(place => Vector3.Distance(place, middle) < SearchMeters).ToList();
        return near.Count > 0 ? near.MinBy(Cost) : (reachable.Count > 0 ? reachable : grid.Places).MinBy(place => Vector3.Distance(place, middle));
    }
}
