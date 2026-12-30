using System;
using System.Collections.Generic;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>
/// What stands beyond the invisible border of a map. Nobody gets there and it has no collision, but a bullet should not break a
/// window that is hidden behind a house, and shards have to land on something. Kept in columns, because only few shots come here.
/// </summary>
public sealed class Outskirts
{
    private const float Column = 4;

    private readonly List<(Vector3 A, Vector3 B, Vector3 C)> m_Triangles = [];
    private readonly Dictionary<(int X, int Z), List<int>> m_Columns = [];

    public int Count => m_Triangles.Count;

    /// <param name="low">Nothing outside of these two is asked for.</param>
    public void Add(Vector3 a, Vector3 b, Vector3 c, Vector3 low, Vector3 high)
    {
        Vector3 min = Vector3.Max(low, Vector3.Min(a, Vector3.Min(b, c))), max = Vector3.Min(high, Vector3.Max(a, Vector3.Max(b, c)));
        for (int x = Cell(min.X); x <= Cell(max.X); x++)
        {
            for (int z = Cell(min.Z); z <= Cell(max.Z); z++)
            {
                if (!m_Columns.TryGetValue((x, z), out List<int>? column))
                {
                    m_Columns[(x, z)] = column = [];
                }

                column.Add(m_Triangles.Count);
            }
        }

        m_Triangles.Add((a, b, c));
    }

    /// <summary>The first surface on a way, from both sides. The normal faces whoever comes.</summary>
    /// <param name="direction">With a length of 1.</param>
    public (float Distance, Vector3 Normal)? FirstHit(Vector3 from, Vector3 direction, float range)
    {
        // From column to column. Whatever is found in one of them is only sure as far as its end.
        float at = 0;
        (int x, int z) = (Cell(from.X), Cell(from.Z));
        float nearest = range;
        Vector3 normal = default;
        while (at <= nearest)
        {
            float nextX = Leave(from.X, direction.X, x), nextZ = Leave(from.Z, direction.Z, z);
            foreach (int index in m_Columns.TryGetValue((x, z), out List<int>? column) ? column : [])
            {
                (Vector3 a, Vector3 b, Vector3 c) = m_Triangles[index];
                if (Meet(a, b, c, from, direction) is float distance && distance < nearest)
                {
                    nearest = distance;
                    normal = Vector3.Normalize(Vector3.Cross(b - a, c - a));
                }
            }

            at = MathF.Min(nextX, nextZ);
            (x, z) = nextX <= nextZ ? (x + MathF.Sign(direction.X), z) : (x, z + MathF.Sign(direction.Z));
        }

        return normal == default ? null : (nearest, Vector3.Dot(normal, direction) > 0 ? -normal : normal);
    }

    private static int Cell(float value) => (int)MathF.Floor(value / Column);

    private static float Leave(float from, float direction, int cell) => MathF.Abs(direction) < 1e-6f ? float.PositiveInfinity : (((cell + (direction > 0 ? 1 : 0)) * Column) - from) / direction;

    private static float? Meet(Vector3 a, Vector3 b, Vector3 c, Vector3 from, Vector3 direction)
    {
        Vector3 one = b - a, two = c - a, p = Vector3.Cross(direction, two);
        float scale = Vector3.Dot(one, p);
        if (MathF.Abs(scale) < 1e-9f)
        {
            return null;
        }

        Vector3 way = from - a, q = Vector3.Cross(way, one);
        float u = Vector3.Dot(way, p) / scale, v = Vector3.Dot(direction, q) / scale, distance = Vector3.Dot(two, q) / scale;
        return u >= 0 && v >= 0 && u + v <= 1 && distance >= 0 ? distance : null;
    }
}
