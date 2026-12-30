using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>
/// How a sheet of glass breaks: straight cracks run away from the hit, others connect them in rings, and what is between them
/// are the shards. The same hit always gives the same cracks, so the shards fall along the cracks that were there before.
/// </summary>
public sealed class GlassFracture
{
    private static readonly float[] m_Rings = [0.022f, 0.06f, 0.125f, 0.23f, 0.38f, 0.6f, 0.92f, 1.4f, 2.1f, 3.2f, 5, 9];

    private readonly Vector2 m_Half;
    private readonly Vector2 m_Hit;
    private readonly Vector2[,] m_Net;
    private readonly int m_RingCount;
    private uint m_State;

    /// <param name="halfSize">Half of the width and height in meters.</param>
    /// <param name="hit">In meters from the middle.</param>
    public GlassFracture(Vector2 halfSize, Vector2 hit, int seed)
    {
        (m_Half, m_Hit, m_State) = (halfSize, Vector2.Clamp(hit, -halfSize * 0.96f, halfSize * 0.96f), ((uint)seed * 2654435761u) + 12345);
        float reach = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) }.Max(corner => (corner * halfSize - m_Hit).Length());
        m_RingCount = Math.Max(3, Array.FindIndex(m_Rings, ring => ring > reach * 1.1f) + 1);
        Rays = 11 + (int)(Next() * 5);
        m_Net = new Vector2[Rays, m_RingCount];
        float turn = Next() * MathF.Tau;
        for (int k = 0; k < Rays; k++)
        {
            float angle = turn + ((k + ((Next() - 0.5f) * 0.8f)) * MathF.Tau / Rays);
            for (int j = 0; j < m_RingCount; j++)
            {
                // Rays are nearly straight, rings are not.
                float drift = (Next() - 0.5f) * 0.1f;
                float radius = m_Rings[j] * (j == m_RingCount - 1 ? 1.1f : 0.72f + (Next() * 0.56f));
                m_Net[k, j] = m_Hit + (new Vector2(MathF.Cos(angle + drift), MathF.Sin(angle + drift)) * radius);
            }
        }
    }

    public int Rays { get; }

    public Vector2 Hit => m_Hit;

    /// <summary>The small hole that the bullet makes at once.</summary>
    public IReadOnlyList<Vector2> Hole => [.. Enumerable.Range(0, Rays).Select(k => Vector2.Clamp(m_Net[k, 0], -m_Half, m_Half))];

    /// <summary>All shards, without the glass of the hole. Together they fill the sheet.</summary>
    /// <param name="largest">Longer ones break once more.</param>
    public List<Vector2[]> Shards(float largest = float.MaxValue)
    {
        List<Vector2[]> result = [];
        for (int k = 0; k < Rays; k++)
        {
            for (int j = 0; j + 1 < m_RingCount; j++)
            {
                int next = (k + 1) % Rays;
                // Two triangles would show a line that is not there, so only bent ones are divided.
                Vector2[] cell = Clip([m_Net[k, j], m_Net[k, j + 1], m_Net[next, j + 1], m_Net[next, j]]);
                if (cell.Length > 2 && AreaOf(cell) > 1e-6f)
                {
                    Divide(cell, largest, result);
                }
            }
        }

        return result;
    }

    /// <summary>Visible cracks: where they start and end and how strong they are, 1 close to the hit.</summary>
    public List<(Vector2 From, Vector2 To, float Strength)> Cracks()
    {
        List<(Vector2, Vector2, float)> result = [];
        for (int k = 0; k < Rays; k++)
        {
            int last = m_RingCount - 1 - (int)(Next() * Next() * 5);
            for (int j = 0; j < m_RingCount - 1; j++)
            {
                float strength = 1 / (1 + (m_Rings[j] * 2.2f));
                if (j < Math.Max(3, last))
                {
                    Add(m_Net[k, j], m_Net[k, j + 1], strength);
                }

                if (Next() < (j < 2 ? 0.85f : j == 2 ? 0.6f : 0.4f - (j * 0.045f)))
                {
                    Add(m_Net[k, j], m_Net[(k + 1) % Rays, j], strength * 0.8f);
                }
            }
        }

        return result;

        void Add(Vector2 from, Vector2 to, float strength)
        {
            if (ClipLine(ref from, ref to))
            {
                result.Add((from, to, strength));
            }
        }
    }

    /// <summary>What stays in the frame: teeth with their foot at the edge. Most of them are at the bottom, where nothing pulls them out.</summary>
    public List<Vector2[]> Teeth()
    {
        List<Vector2[]> result = [];
        foreach (Vector2[] shard in Shards(0.55f))
        {
            for (int i = 0; i < shard.Length; i++)
            {
                Vector2 a = shard[i], b = shard[(i + 1) % shard.Length];
                if (SideOf(a, b) is not Vector2 side || (b - a).Length() < 0.012f || Next() > (side.Y < 0 ? 0.92f : side.Y > 0 ? 0.62f : 0.78f))
                {
                    continue;
                }

                // The tip is where the cracks met, or a bit closer if the piece broke once more.
                Vector2 foot = (a + b) / 2;
                Vector2 far = shard.MaxBy(point => -Vector2.Dot(point - foot, side));
                float height = Math.Min(-Vector2.Dot(far - foot, side), 0.05f + ((b - a).Length() * 1.7f)) * (0.5f + (Next() * 0.5f));
                Vector2 tip = foot + ((far - foot) * Math.Clamp(height / Math.Max(0.001f, -Vector2.Dot(far - foot, side)), 0, 1));
                if (height > 0.008f)
                {
                    // Not a straight triangle: one side has a step.
                    float share = 0.35f + (Next() * 0.35f);
                    Vector2 bend = Vector2.Lerp(b, tip, share) + ((foot - b) * 0.18f * Next());
                    result.Add([a, b, bend, tip]);
                }
            }
        }

        return result;
    }

    public static float AreaOf(IReadOnlyList<Vector2> polygon)
    {
        float sum = 0;
        for (int i = 0; i < polygon.Count; i++)
        {
            Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Count];
            sum += (a.X * b.Y) - (a.Y * b.X);
        }

        return MathF.Abs(sum) / 2;
    }

    /// <summary>Outside of the edge that a line runs along, or null if it is inside of the sheet.</summary>
    private Vector2? SideOf(Vector2 a, Vector2 b)
    {
        const float near = 0.0005f;
        return MathF.Abs(a.Y + m_Half.Y) < near && MathF.Abs(b.Y + m_Half.Y) < near ? -Vector2.UnitY
            : MathF.Abs(a.Y - m_Half.Y) < near && MathF.Abs(b.Y - m_Half.Y) < near ? Vector2.UnitY
            : MathF.Abs(a.X + m_Half.X) < near && MathF.Abs(b.X + m_Half.X) < near ? -Vector2.UnitX
            : MathF.Abs(a.X - m_Half.X) < near && MathF.Abs(b.X - m_Half.X) < near ? Vector2.UnitX : null;
    }

    private void Divide(Vector2[] shard, float largest, List<Vector2[]> result)
    {
        (Vector2 from, Vector2 to) = (shard[0], shard[0]);
        foreach (Vector2 a in shard)
        {
            foreach (Vector2 b in shard)
            {
                (from, to) = (b - a).LengthSquared() > (to - from).LengthSquared() ? (a, b) : (from, to);
            }
        }

        Vector2 way = to - from;
        if (way.Length() <= largest)
        {
            result.Add(shard);
            return;
        }

        // Across its longest side, but never exactly in the middle or at a right angle
        Vector2 middle = from + (way * (0.36f + (Next() * 0.28f)));
        float angle = (Next() - 0.5f) * 0.9f;
        Vector2 normal = Vector2.Normalize(new Vector2((way.X * MathF.Cos(angle)) - (way.Y * MathF.Sin(angle)), (way.X * MathF.Sin(angle)) + (way.Y * MathF.Cos(angle))));
        foreach (float side in new[] { 1f, -1f })
        {
            Vector2[] half = Cut(shard, normal * side, -Vector2.Dot(middle, normal) * side);
            if (half.Length > 2 && AreaOf(half) > 1e-6f)
            {
                Divide(half, largest, result);
            }
        }
    }

    private Vector2[] Clip(Vector2[] polygon)
    {
        polygon = Cut(polygon, Vector2.UnitX, m_Half.X);
        polygon = Cut(polygon, -Vector2.UnitX, m_Half.X);
        polygon = Cut(polygon, Vector2.UnitY, m_Half.Y);
        return Cut(polygon, -Vector2.UnitY, m_Half.Y);
    }

    /// <summary>The part of a polygon where the distance to a line is positive.</summary>
    private static Vector2[] Cut(Vector2[] polygon, Vector2 normal, float offset)
    {
        List<Vector2> result = [];
        for (int i = 0; i < polygon.Length; i++)
        {
            Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Length];
            float near = Vector2.Dot(a, normal) + offset, far = Vector2.Dot(b, normal) + offset;
            if (near >= 0)
            {
                result.Add(a);
            }

            if ((near > 0 && far < 0) || (near < 0 && far > 0))
            {
                result.Add(Vector2.Lerp(a, b, near / (near - far)));
            }
        }

        return [.. result];
    }

    private bool ClipLine(ref Vector2 from, ref Vector2 to)
    {
        float start = 0, end = 1;
        Vector2 way = to - from;
        for (int axis = 0; axis < 2; axis++)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                float near = m_Half[axis] - (from[axis] * side), slope = way[axis] * side;
                if (MathF.Abs(slope) < 1e-7f)
                {
                    if (near < 0)
                    {
                        return false;
                    }
                }
                else if (slope > 0)
                {
                    end = MathF.Min(end, near / slope);
                }
                else
                {
                    start = MathF.Max(start, near / slope);
                }
            }
        }

        if (end - start < 1e-4f)
        {
            return false;
        }

        (from, to) = (from + (way * start), from + (way * end));
        return true;
    }

    private float Next()
    {
        m_State = (m_State * 1664525) + 1013904223;
        uint mixed = (m_State ^ (m_State >> 15)) * 2246822519u;
        return ((mixed ^ (mixed >> 13)) & 0xFFFFFF) / (float)0x1000000;
    }
}
