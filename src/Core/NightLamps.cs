using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

/// <param name="Wall">Only for a lamp that has no body in the model of the map: direction away from its wall, or up if it stands on the ground.</param>
public sealed record NightLamp(Vector3 Position, string Color, float Energy, float Range, Vector3? Wall = null);

/// <summary>
/// Finds out where light shines at night. Only calculated from the map and its model, without chance,
/// so everybody sees the same without any message about it.
/// </summary>
public static class NightLamps
{
    private const string Warm = "#ffb871";
    private const float UsualRange = 7.5f;

    /// <summary>Lamps of the model that are closer together share one light.</summary>
    private const float Apart = 5;

    /// <summary>No automatic lamp if there is another one within this distance.</summary>
    private const float AutomaticApart = 17;
    private const float AutomaticHeight = 2.7f;
    private const float WallDistance = 7;

    /// <summary>What is further outside of the border lights up nothing that matters.</summary>
    private const float Outside = 8;

    private static readonly Vector3[] m_Sides = [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ];

    /// <summary>All lamps that are only on at night.</summary>
    /// <param name="glowing">Parts of the model that look like lamps.</param>
    public static IReadOnlyList<NightLamp> Create(GameMap map, IEnumerable<Aabb> glowing)
    {
        NightLight night = map.Light.Night ?? new NightLight();
        List<NightLamp> always = [.. map.Light.Lamps.Select(Read)];
        List<NightLamp> lamps = [.. always, .. night.Lamps.Select(Read)];
        foreach (Aabb body in glowing)
        {
            Vector3 middle = (body.Min + body.Max) / 2;
            if (IsInside(map, middle, -Outside) && !lamps.Any(lamp => IsNear(lamp.Position, middle, Apart)))
            {
                lamps.Add(LightOf(map, middle));
            }
        }

        if (night.AutoLamps)
        {
            // Wherever something stands, somebody walks around. First walls, then lanterns on the ground where no wall is close.
            foreach (Vector3 place in map.LooseDecor.Select(piece => piece.Position).Concat(map.Spawns.Select(spawn => spawn.Position)))
            {
                if (!lamps.Any(lamp => IsNear(lamp.Position, place, AutomaticApart)) && OnWall(map, place) is NightLamp lamp)
                {
                    lamps.Add(lamp);
                }
            }

            foreach (MapDecor piece in map.LooseDecor)
            {
                if (!lamps.Any(lamp => IsNear(lamp.Position, piece.Position, AutomaticApart)) && OnGround(map, piece) is NightLamp lamp)
                {
                    lamps.Add(lamp);
                }
            }
        }

        return lamps.Take(MapLight.MaxLamps).Skip(always.Count).ToList();
    }

    /// <summary>The parts of a surface that are not connected with each other, for example each window.</summary>
    public static List<Aabb> Islands(IReadOnlyList<Vector3> points, IReadOnlyList<int> triangles)
    {
        // Points at the same place count as one, models have several for one corner.
        var numbers = new Dictionary<(int, int, int), int>();
        int[] same = [.. points.Select(point =>
        {
            var key = ((int)MathF.Round(point.X * 500), (int)MathF.Round(point.Y * 500), (int)MathF.Round(point.Z * 500));
            return numbers.TryGetValue(key, out int number) ? number : numbers[key] = numbers.Count;
        })];
        int[] parents = [.. Enumerable.Range(0, numbers.Count)];
        int Root(int number)
        {
            while (parents[number] != number)
            {
                number = parents[number] = parents[parents[number]];
            }

            return number;
        }

        for (int i = 0; i + 2 < triangles.Count; i += 3)
        {
            parents[Root(same[triangles[i + 1]])] = Root(same[triangles[i]]);
            parents[Root(same[triangles[i + 2]])] = Root(same[triangles[i]]);
        }

        var places = new Dictionary<int, int>();
        var result = new List<Aabb>();
        for (int i = 0; i + 2 < triangles.Count; i++)
        {
            Vector3 point = points[triangles[i]];
            int root = Root(same[triangles[i]]);
            if (places.TryGetValue(root, out int place))
            {
                result[place] = new Aabb(Vector3.Min(result[place].Min, point), Vector3.Max(result[place].Max, point));
            }
            else
            {
                places[root] = result.Count;
                result.Add(new Aabb(point, point));
            }
        }

        return result;
    }

    /// <summary>Whether there is light behind a window. Only upright flat ones of a usual size, no shards.</summary>
    public static bool IsLit(in Aabb window, float share)
    {
        Vector3 size = window.Max - window.Min;
        float wide = MathF.Max(size.X, size.Z);
        if (MathF.Min(size.X, size.Z) > 0.06f || size.Y < 0.5f || wide < 0.5f)
        {
            return false;
        }

        Vector3 middle = (window.Min + window.Max) * 5;
        uint number = ((uint)(int)MathF.Round(middle.X) * 73856093u) ^ ((uint)(int)MathF.Round(middle.Y) * 19349663u) ^ ((uint)(int)MathF.Round(middle.Z) * 83492791u);
        number = (number ^ (number >> 13)) * 1274126177u;
        return ((number ^ (number >> 16)) % 1000) < share * 1000;
    }

    private static NightLamp Read(MapLamp lamp) => new(new Vector3(lamp.Position[0], lamp.Position[1], lamp.Position[2]), lamp.Color, lamp.Energy, lamp.Range);

    /// <summary>The light sits a little below the lamp, or above it if the lamp is in the ground. High ones reach the ground, too.</summary>
    private static NightLamp LightOf(GameMap map, Vector3 body)
    {
        float height = map.FirstHit(body, -Vector3.UnitY, 20) is (float distance, _) ? distance : 3;
        float range = Math.Clamp(height * 1.7f, UsualRange, 20);
        return new NightLamp(body + new Vector3(0, height < 1 ? 0.4f : -0.45f, 0), Warm, 0.8f * range / UsualRange, range);
    }

    /// <summary>On the closest wall that is high and wide enough, or null.</summary>
    private static NightLamp? OnWall(GameMap map, Vector3 place)
    {
        var up = new Vector3(0, AutomaticHeight, 0);
        if (!map.IsFreeLine(place + new Vector3(0, 0.3f, 0), up))
        {
            return null;
        }

        NightLamp? best = null;
        float nearest = WallDistance;
        foreach (Vector3 side in m_Sides)
        {
            if (map.FirstHit(place + up, side, nearest) is not (float distance, Vector3 normal) || distance < 0.3f || normal != -side)
            {
                continue;
            }

            Vector3 point = place + up + (side * distance);
            if (map.BoxAt(point) is MapBox { Bounds: Aabb wall, Build: BoxBuild.Wall } && wall.Max.Y > point.Y + 0.25f && wall.Min.Y < point.Y - 0.6f
                && (side.X != 0 ? wall.Max.Z - wall.Min.Z : wall.Max.X - wall.Min.X) > 0.9f && IsInside(map, point, 0.6f)
                && map.IsFree(new Aabb(point + (normal * 0.2f) - new Vector3(0.1f), point + (normal * 0.2f) + new Vector3(0.1f))))
            {
                (best, nearest) = (new NightLamp(point + (normal * 0.2f), Warm, 0.75f, UsualRange, normal), distance);
            }
        }

        return best;
    }

    /// <summary>Beside something that stands on the ground, or null.</summary>
    private static NightLamp? OnGround(GameMap map, MapDecor piece)
    {
        var middle = new Vector3(0, 0.45f, 0);
        foreach (Vector3 side in m_Sides)
        {
            Vector3 place = piece.Position + (side * 0.7f);
            if (map.IsFreeLine(piece.Position + middle, side) && map.FirstHit(place + middle, -Vector3.UnitY, 0.6f) is (float distance, _) && MathF.Abs(distance - middle.Y) < 0.06f)
            {
                return new NightLamp(place + middle, Warm, 0.6f, UsualRange, Vector3.UnitY);
            }
        }

        return null;
    }

    /// <param name="margin">Distance from the border, less than 0 for outside.</param>
    private static bool IsInside(GameMap map, Vector3 point, float margin) =>
        point.X > map.EdgeMin.X + margin && point.X < map.EdgeMax.X - margin && point.Z > map.EdgeMin.Z + margin && point.Z < map.EdgeMax.Z - margin;

    private static bool IsNear(Vector3 a, Vector3 b, float distance) => MathF.Abs(a.Y - b.Y) < 5 && Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z)) < distance;
}
