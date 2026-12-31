using System;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>
/// The map from above: how high the topmost surface is at every place. Whatever lies below it stays dry. Only for picture and sound.
/// </summary>
public sealed class RainCover
{
    /// <summary>Side of one cell in meters, a little more on very large maps.</summary>
    private const float FinestCell = 0.2f;
    private const int MostCells = 640;

    /// <summary>Beyond the border of the map nothing stands in the way of the rain.</summary>
    public const float Open = -50;

    /// <summary>A point may lie this far below the surface it belongs to.</summary>
    private const float Tolerance = 0.35f;

    private readonly float[] m_Heights;

    /// <param name="min">Corner of the area with the lowest x and z.</param>
    public RainCover(Vector2 min, Vector2 max)
    {
        Min = min;
        Vector2 size = Vector2.Max(max - min, new Vector2(1));
        Cell = MathF.Max(FinestCell, MathF.Max(size.X, size.Y) / MostCells);
        (Width, Depth) = (Math.Max(1, (int)MathF.Ceiling(size.X / Cell)), Math.Max(1, (int)MathF.Ceiling(size.Y / Cell)));
        m_Heights = new float[Width * Depth];
        Array.Fill(m_Heights, Open);
    }

    public Vector2 Min { get; }
    public float Cell { get; }
    public int Width { get; }
    public int Depth { get; }

    /// <summary>Row by row, the lowest z first.</summary>
    public ReadOnlySpan<float> Heights => m_Heights;

    /// <summary>From the collision alone. The walls around the map that nobody sees do not count.</summary>
    public static RainCover Of(GameMap map)
    {
        var cover = new RainCover(new Vector2(map.EdgeMin.X, map.EdgeMin.Z), new Vector2(map.EdgeMax.X, map.EdgeMax.Z));
        foreach (MapBox box in map.Boxes)
        {
            cover.Add(box.Bounds);
        }

        // Drops splash on the water, not on the ground below it.
        foreach (MapPool pool in map.Pools)
        {
            cover.Add(pool.Area);
        }

        return cover;
    }

    public void Add(in Aabb box)
    {
        for (int z = First(box.Min.Z - Min.Y); z < Math.Min(Depth, First(box.Max.Z - Min.Y)); z++)
        {
            for (int x = First(box.Min.X - Min.X); x < Math.Min(Width, First(box.Max.X - Min.X)); x++)
            {
                Raise(x, z, box.Max.Y);
            }
        }
    }

    /// <summary>One triangle of the visible map. Roofs and awnings often have no collision of the same shape.</summary>
    public void Add(Vector3 a, Vector3 b, Vector3 c)
    {
        Vector2 p = Flat(a), q = Flat(b), r = Flat(c);
        float area = Cross(q - p, r - p);
        if (MathF.Abs(area) < 1e-6f)
        {
            return;
        }

        Vector2 low = Vector2.Min(p, Vector2.Min(q, r)), high = Vector2.Max(p, Vector2.Max(q, r));
        for (int z = First(low.Y); z < Math.Min(Depth, First(high.Y)); z++)
        {
            for (int x = First(low.X); x < Math.Min(Width, First(high.X)); x++)
            {
                var middle = new Vector2((x + 0.5f) * Cell, (z + 0.5f) * Cell);
                float u = Cross(r - q, middle - q) / area;
                float v = Cross(p - r, middle - r) / area;
                if (u >= 0 && v >= 0 && u + v <= 1)
                {
                    Raise(x, z, (a.Y * u) + (b.Y * v) + (c.Y * (1 - u - v)));
                }
            }
        }
    }

    public float HeightAt(float x, float z)
    {
        int column = (int)MathF.Floor((x - Min.X) / Cell), row = (int)MathF.Floor((z - Min.Y) / Cell);
        return column < 0 || row < 0 || column >= Width || row >= Depth ? Open : m_Heights[(row * Width) + column];
    }

    /// <summary>Whether rain falls on a point.</summary>
    public bool IsOpen(Vector3 point) => point.Y + Tolerance > HeightAt(point.X, point.Z);

    /// <summary>How much of the sky is free around a listener: 1 in the middle of a square, 0 deep inside of a building.</summary>
    public float ShareAround(Vector3 ear)
    {
        float open = IsOpen(ear) ? 2 : 0, all = 2;
        foreach (float reach in (ReadOnlySpan<float>)[1.5f, 3.5f, 6.5f])
        {
            for (int i = 0; i < 8; i++)
            {
                (float sin, float cos) = MathF.SinCos((i + (reach * 0.3f)) * MathF.Tau / 8);
                float weight = 1.5f / (1 + reach);
                open += IsOpen(ear + new Vector3(sin * reach, 0, cos * reach)) ? weight : 0;
                all += weight;
            }
        }

        return open / all;
    }

    /// <summary>The first cell whose middle lies behind a place.</summary>
    private int First(float meters) => Math.Max(0, (int)MathF.Ceiling((meters / Cell) - 0.5f));

    private void Raise(int x, int z, float height)
    {
        ref float old = ref m_Heights[(z * Width) + x];
        old = MathF.Max(old, height);
    }

    private Vector2 Flat(Vector3 point) => new(point.X - Min.X, point.Z - Min.Y);

    private static float Cross(Vector2 a, Vector2 b) => (a.X * b.Y) - (a.Y * b.X);
}
