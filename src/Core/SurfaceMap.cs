using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>What a surface is made of. Decides how steps sound and what a bullet knocks out of it.</summary>
public enum SurfaceKind : byte
{
    Concrete,
    Wood,
    Metal,
    Sand,
    Grass,
    Tiles,
    Water,
    Glass,
    Plastic,
}

/// <summary>
/// Finds the material at a place of the visible map. The boxes of the collision only know it roughly, because one box can
/// carry a floor of planks, tiles and sand. Only for picture and sound, the server never needs it.
/// </summary>
public sealed class SurfaceMap
{
    private const float CellSize = 1;

    /// <summary>The model may differ from the collision by a few centimeters.</summary>
    private const float Tolerance = 0.16f;

    /// <summary>A larger triangle belongs to the landscape far outside.</summary>
    private const int MaxCells = 20000;

    private readonly Aabb m_Area;
    private readonly List<(Vector3 A, Vector3 B, Vector3 C, Vector3 Normal, SurfaceKind Kind)> m_Triangles = [];
    /// <summary>One for each triangle.</summary>
    private readonly List<float> m_Grains = [];
    /// <summary>One for each triangle.</summary>
    private readonly List<StepKind> m_Steps = [];
    private readonly Dictionary<(int X, int Y, int Z), List<int>> m_Cells = [];
    private readonly List<float> m_WaterLevels = [];

    /// <param name="area">Where players can be. Everything outside of it is left out.</param>
    public SurfaceMap(Aabb area)
    {
        m_Area = new Aabb(area.Min - new Vector3(1), area.Max + new Vector3(1));
    }

    public int Count => m_Triangles.Count;

    /// <summary>Height of water that covers the whole map, or null. It changes while the game runs.</summary>
    public float? Flood { get; set; }

    /// <summary>Box around all parts of the collision.</summary>
    public static Aabb AreaOf(GameMap map)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (MapBox box in map.Boxes)
        {
            min = Vector3.Min(min, box.Bounds.Min);
            max = Vector3.Max(max, box.Bounds.Max);
        }

        return new Aabb(min, max);
    }

    /// <param name="steps">Null if steps sound as usual for this kind.</param>
    /// <param name="grain">Which way boards run, as tools/assets/wood_grain.py writes it: 1 lying, 0.75 along z on the ground, 0.5 upright.</param>
    public void Add(Vector3 a, Vector3 b, Vector3 c, SurfaceKind kind, StepKind? steps = null, float grain = 1)
    {
        Vector3 min = Vector3.Max(Vector3.Min(a, Vector3.Min(b, c)), m_Area.Min);
        Vector3 max = Vector3.Min(Vector3.Max(a, Vector3.Max(b, c)), m_Area.Max);
        Vector3 normal = Vector3.Cross(b - a, c - a);
        float size = normal.Length();
        if (size < 1e-8f || min.X > max.X || min.Y > max.Y || min.Z > max.Z)
        {
            return;
        }

        (int X, int Y, int Z) first = CellOf(min - new Vector3(Tolerance));
        (int X, int Y, int Z) last = CellOf(max + new Vector3(Tolerance));
        if ((long)(last.X - first.X + 1) * (last.Y - first.Y + 1) * (last.Z - first.Z + 1) > MaxCells)
        {
            return;
        }

        normal /= size;
        int number = m_Triangles.Count;
        m_Triangles.Add((a, b, c, normal, kind));
        m_Grains.Add(grain);
        m_Steps.Add(steps ?? StepKinds.Of(kind));
        for (int x = first.X; x <= last.X; x++)
        {
            for (int y = first.Y; y <= last.Y; y++)
            {
                for (int z = first.Z; z <= last.Z; z++)
                {
                    if (!m_Cells.TryGetValue((x, y, z), out List<int>? cell))
                    {
                        m_Cells[(x, y, z)] = cell = [];
                    }

                    cell.Add(number);
                }
            }
        }

        if (kind == SurfaceKind.Water && MathF.Abs(normal.Y) > 0.9f && !m_WaterLevels.Exists(level => MathF.Abs(level - a.Y) < 0.05f))
        {
            m_WaterLevels.Add(a.Y);
        }
    }

    /// <summary>Material of the surface that is closest to a point and faces roughly the same way, or null if there is none.</summary>
    public SurfaceKind? At(Vector3 point, Vector3 normal) => Nearest(point, normal) is int number ? m_Triangles[number].Kind : null;

    /// <summary>How steps sound at a place on the ground, or null if there is none. Water is not asked here.</summary>
    public StepKind? StepsAt(Vector3 point) => Nearest(point, Vector3.UnitY) is int number ? m_Steps[number] : null;

    private int? Nearest(Vector3 point, Vector3 normal)
    {
        int? result = null;
        float nearest = Tolerance;
        foreach (int number in Around(point))
        {
            (Vector3 a, Vector3 b, Vector3 c, Vector3 side, SurfaceKind kind) = m_Triangles[number];
            float distance = MathF.Abs(Vector3.Dot(point - a, side));
            if (kind != SurfaceKind.Water && distance < nearest && MathF.Abs(Vector3.Dot(side, normal)) > 0.6f && Covers(a, b, c, side, point))
            {
                (nearest, result) = (distance, number);
            }
        }

        return result;
    }

    /// <summary>Distance to the first triangle on a short way, or null if there is none.</summary>
    /// <param name="direction">With a length of 1.</param>
    public float? Hit(Vector3 from, Vector3 direction, float range) => First(from, direction, range)?.Distance;

    /// <summary>Where a mark lies on the picture of the map, which may be in front of or behind the collision, as in the folds of sheet metal.</summary>
    /// <param name="normal">Of the collision, with a length of 1.</param>
    /// <param name="ahead">How far the surface may be in front of the point.</param>
    /// <param name="behind">How far it may be behind it.</param>
    /// <returns>Also which way the surface faces there, which way boards run, and what it is made of, or null if there is nothing.</returns>
    public (Vector3 Point, Vector3 Normal, Vector3 Grain, SurfaceKind Kind)? Rest(Vector3 point, Vector3 normal, float ahead, float behind)
    {
        Vector3 from = point + (normal * ahead);
        if (First(from, -normal, ahead + behind) is not (float distance, int number))
        {
            return null;
        }

        Vector3 side = m_Triangles[number].Normal;
        side = Vector3.Dot(side, normal) < 0 ? -side : side;
        float grain = m_Grains[number];
        Vector3 along = MathF.Abs(side.Y) > 0.7f ? grain is > 0.6f and < 0.9f ? Vector3.UnitZ : Vector3.UnitX
            : grain < 0.6f ? Vector3.UnitY : Vector3.Cross(Vector3.UnitY, side);
        return (from - (normal * distance), side, Vector3.Normalize(along - (side * Vector3.Dot(along, side))), m_Triangles[number].Kind);
    }

    /// <summary>What a bullet meets on the picture of the map before it reaches the collision, such as a door that is drawn in front of its wall.</summary>
    /// <param name="point">Where the collision has stopped it.</param>
    /// <param name="back">Where it came from, with a length of 1.</param>
    /// <param name="reach">How far to look back.</param>
    /// <returns>Null if there is nothing, or only something too thin for a mark, such as a cable.</returns>
    public (Vector3 Point, Vector3 Normal, Vector3 Grain, SurfaceKind Kind)? Front(Vector3 point, Vector3 back, float reach)
    {
        const float half = 0.05f, room = 0.04f;
        if (Rest(point, back, reach, 0) is not (Vector3 place, Vector3 side, Vector3 grain, SurfaceKind kind) || Vector3.Dot(side, back) < 0.05f)
        {
            return null;
        }

        Vector3 across = Vector3.Cross(side, grain);
        int sides = new[] { grain, -grain, across, -across }.Count(way => Rest(place + (way * half), side, room, room) is not null);
        return sides >= 3 ? (place, side, grain, kind) : null;
    }

    private (float Distance, int Number)? First(Vector3 from, Vector3 direction, float range)
    {
        (float Distance, int Number)? result = null;
        HashSet<List<int>> seen = [];
        for (float way = 0; way < range + CellSize; way += CellSize / 2)
        {
            List<int> cell = Around(from + (direction * MathF.Min(way, range)));
            if (cell.Count == 0 || !seen.Add(cell))
            {
                continue;
            }

            foreach (int number in cell)
            {
                (Vector3 a, Vector3 b, Vector3 c, Vector3 side, SurfaceKind kind) = m_Triangles[number];
                float slope = Vector3.Dot(direction, side);
                if (kind == SurfaceKind.Water || MathF.Abs(slope) < 0.05f)
                {
                    continue;
                }

                float distance = Vector3.Dot(a - from, side) / slope;
                if (distance >= 0 && distance <= range && !(distance >= result?.Distance) && Covers(a, b, c, side, from + (direction * distance)))
                {
                    result = (distance, number);
                }
            }
        }

        return result;
    }

    /// <summary>Height of the water above a point, or null if the point is dry.</summary>
    /// <param name="depth">Water that is higher than this above the point does not count.</param>
    public float? WaterAbove(Vector3 point, float depth)
    {
        if (Flood is float flood && flood > point.Y)
        {
            return flood < point.Y + depth ? flood : null;
        }

        foreach (float level in m_WaterLevels)
        {
            if (level > point.Y && level < point.Y + depth && IsWater(new Vector3(point.X, level, point.Z)))
            {
                return level;
            }
        }

        return null;
    }

    /// <summary>Where a way enters the water, or null.</summary>
    public Vector3? WaterHit(Vector3 from, Vector3 to)
    {
        Vector3? result = null;
        float first = 1;
        if (Flood is float flood && from.Y > flood && to.Y < flood)
        {
            first = (flood - from.Y) / (to.Y - from.Y);
            result = Vector3.Lerp(from, to, first);
        }

        foreach (float level in m_WaterLevels)
        {
            float share = (level - from.Y) / (to.Y - from.Y);
            if (from.Y > level && to.Y < level && share < first && IsWater(Vector3.Lerp(from, to, share)))
            {
                (first, result) = (share, Vector3.Lerp(from, to, share));
            }
        }

        return result;
    }

    private bool IsWater(Vector3 point)
    {
        foreach (int number in Around(point))
        {
            (Vector3 a, Vector3 b, Vector3 c, Vector3 side, SurfaceKind kind) = m_Triangles[number];
            if (kind == SurfaceKind.Water && MathF.Abs(side.Y) > 0.9f && MathF.Abs(point.Y - a.Y) < Tolerance && Covers(a, b, c, side, point))
            {
                return true;
            }
        }

        return false;
    }

    private List<int> Around(Vector3 point) => m_Cells.TryGetValue(CellOf(point), out List<int>? cell) ? cell : [];

    private static (int X, int Y, int Z) CellOf(Vector3 point) =>
        ((int)MathF.Floor(point.X / CellSize), (int)MathF.Floor(point.Y / CellSize), (int)MathF.Floor(point.Z / CellSize));

    /// <summary>Whether a point lies above a triangle, with a little room at the edges against gaps.</summary>
    private static bool Covers(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Vector3 point)
    {
        const float room = 0.01f;
        return Side(a, b) && Side(b, c) && Side(c, a);

        bool Side(Vector3 from, Vector3 to)
        {
            Vector3 edge = to - from;
            return Vector3.Dot(Vector3.Cross(edge, point - from), normal) >= -room * edge.Length();
        }
    }
}
