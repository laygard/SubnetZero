using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using SubnetZero.Core;

namespace SubnetZero.Tests;

/// <summary>
/// Tool: spreads camps with several starting points each over a map and writes them into its file.
/// Modes without sides of their own use them, so nobody always starts in the same corners.
/// </summary>
internal static class Camps
{
    private const int PerCamp = 5;
    private const float CampRadius = 4;
    private const float SpawnDistance = 1.5f;

    public static void Write(string file, int camps)
    {
        string text = File.ReadAllText(file);
        GameMap map = GameMap.Parse(Path.GetFileNameWithoutExtension(file), text);
        var grid = new NavGrid(map);
        // Not in pools and harbours. Only where there is some room, and where everybody gets away again on foot.
        List<Vector3> places = grid.Places.Where(place => place.Y > -0.5f && map.Decor.All(thing => Vector3.Distance(thing.Position, place) > 1.4f) && map.IsFree(PlayerState.BoundsAt(place + new Vector3(0, 0.02f, 0), 2.2f)) && Room(map, place) > 5 && new Vector2(place.X, place.Z).Length() > 1.5f).ToList();
        var middles = new List<Vector3>();
        // The first one in the middle, each further one as far away as possible from all others.
        Vector3 center = places.Aggregate(Vector3.Zero, (sum, place) => sum + place) / places.Count;
        middles.Add(places.OrderBy(place => Vector3.DistanceSquared(place, center)).First());
        while (middles.Count < camps)
        {
            middles.Add(places.Where(place => Around(grid, places, place).Count >= PerCamp)
                .OrderByDescending(place => middles.Min(middle => Vector3.DistanceSquared(middle, place))).First());
        }

        // Then every camp moves into the middle of its part of the map, away from the corners.
        for (int round = 0; round < 15; round++)
        {
            middles = places.GroupBy(place => middles.MinBy(middle => Vector3.DistanceSquared(middle, place)))
                .Select(part => part.Aggregate(Vector3.Zero, (sum, place) => sum + place) / part.Count())
                .Select(wish => places.OrderBy(place => Vector3.DistanceSquared(place, wish)).First(place => Around(grid, places, place).Count >= PerCamp)).Distinct().ToList();
        }

        var taken = map.Spawns.Select(spawn => spawn.Position).ToList();
        var lines = new StringBuilder();
        foreach (Vector3 middle in middles)
        {
            foreach (Vector3 place in Around(grid, places, middle).Where(place => taken.All(other => Vector3.Distance(other, place) > 1.2f)))
            {
                taken.Add(place);
                lines.Append(CultureInfo.InvariantCulture, $"    {{ \"position\": [{place.X:0.##}, {place.Y + 0.02f:0.##}, {place.Z:0.##}], \"yaw\": {Open(map, place)} }},\n");
            }
        }

        const string Start = "\"spawns\": [";
        int at = text.IndexOf(Start, StringComparison.Ordinal) + Start.Length;
        File.WriteAllText(file, text.Insert(at, "\n" + lines.ToString().TrimEnd('\n')));
        Console.WriteLine($"{map.Id}: {string.Join("  ", middles.Select(middle => $"{middle.X:0},{middle.Y:0.#},{middle.Z:0}"))}");
    }

    private static List<Vector3> Around(NavGrid grid, List<Vector3> places, Vector3 middle)
    {
        var chosen = new List<Vector3>();
        foreach (Vector3 place in places.Where(place => Vector3.Distance(place, middle) < CampRadius).OrderBy(place => Vector3.DistanceSquared(place, middle)))
        {
            if (chosen.All(other => Vector3.Distance(other, place) >= SpawnDistance) && grid.CanWalkStraight(middle, place))
            {
                chosen.Add(place);
            }

            if (chosen.Count == PerCamp)
            {
                break;
            }
        }

        return chosen;
    }

    private static float Room(GameMap map, Vector3 place) => Enumerable.Range(0, 8).Sum(i => Free(map, place, i * 45)) / 8;

    private static int Open(GameMap map, Vector3 place) => Enumerable.Range(0, 24).Select(i => i * 15)
        .Where(degrees => Vector3.Dot(PlayerState.DirectionFromAngles(degrees * MathF.PI / 180, 0), -place) > 0.5f).DefaultIfEmpty().OrderByDescending(degrees => Free(map, place, degrees)).First();

    private static float Free(GameMap map, Vector3 place, int degrees) =>
        map.FirstHit(place + new Vector3(0, 1.5f, 0), PlayerState.DirectionFromAngles(degrees * MathF.PI / 180, 0), 40)?.Distance ?? 40;
}
