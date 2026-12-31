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

    /// <summary>In a room the foot of its walls stays this clean below a hole in the roof.</summary>
    private const float NearInRooms = 0.4f;

    private readonly float[] m_Heights;
    private GameMap? m_Map;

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
        var cover = new RainCover(new Vector2(map.EdgeMin.X, map.EdgeMin.Z), new Vector2(map.EdgeMax.X, map.EdgeMax.Z)) { m_Map = map };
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

    /// <summary>
    /// For what age does to walls and grounds: how high the ground stands around every cell, and how closely it is surrounded by walls,
    /// from 0 in the open to 1 in a corner. Row by row like <see cref="Heights"/>.
    /// </summary>
    public (float Ground, float Near)[] Surroundings()
    {
        // Eaves reach out over the foot of a wall, so one has to look farther than they do to find the street.
        int reach = Math.Max(1, (int)MathF.Round(GroundReach / Cell)), near = Math.Max(1, (int)MathF.Round(NearReach / Cell));
        float[] ground = Least(Least(m_Heights, reach, 1, 0), reach, 0, 1);
        var walls = new float[m_Heights.Length];
        for (int i = 0; i < walls.Length; i++)
        {
            walls[i] = ground[i] > Open && m_Heights[i] - ground[i] > LowestWall ? 1 : 0;
        }

        walls = Mean(Mean(walls, near, 1, 0), near, 0, 1);
        // Steps and edges of the ground must not be seen as lines on a wall.
        ground = Mean(Mean(ground, 1, 1, 0), 1, 0, 1);
        var all = new (float, float)[walls.Length];
        var rooms = new bool?[walls.Length];
        for (int i = 0; i < all.Length; i++)
        {
            // From above the edge of a roof looks like a wall. In a room dirt and moss would lie along it as a straight band.
            all[i] = (ground[i], walls[i] > 0 && IsOpenRoom(i, ground[i], rooms) ? walls[i] * NearInRooms : walls[i]);
        }

        return all;
    }

    /// <summary>Looks only once for four cells, together they are no wider than a wall.</summary>
    private bool IsOpenRoom(int cell, float ground, bool?[] known)
    {
        (int row, int column) = Math.DivRem(cell, Width);
        var place = new Vector3(Min.X + ((column + 0.5f) * Cell), ground, Min.Y + ((row + 0.5f) * Cell));
        return m_Map is not null && IsOpen(place) && (known[(row / 2 * 2 * Width) + (column / 2 * 2)] ??= IsRoom(m_Map, place));
    }

    private const float GroundReach = 1.2f;
    private const float NearReach = 0.6f;
    private const float LowestWall = 0.5f;

    private float[] Least(float[] from, int reach, int right, int down) => Around(from, reach, right, down, float.PositiveInfinity, MathF.Min, (sum, _) => sum);

    private float[] Mean(float[] from, int reach, int right, int down) => Around(from, reach, right, down, 0, (sum, value) => sum + value, (sum, count) => sum / count);

    private float[] Around(float[] from, int reach, int right, int down, float start, Func<float, float, float> add, Func<float, int, float> end)
    {
        var to = new float[from.Length];
        for (int z = 0; z < Depth; z++)
        {
            for (int x = 0; x < Width; x++)
            {
                float sum = start;
                int count = 0;
                for (int i = -reach; i <= reach; i++)
                {
                    int column = x + (i * right), row = z + (i * down);
                    if (column >= 0 && row >= 0 && column < Width && row < Depth)
                    {
                        sum = add(sum, from[(row * Width) + column]);
                        count++;
                    }
                }

                to[(z * Width) + x] = end(sum, count);
            }
        }

        return to;
    }

    /// <summary>Whether rain falls on a point.</summary>
    public bool IsOpen(Vector3 point) => point.Y + Tolerance > HeightAt(point.X, point.Z);

    /// <summary>
    /// Whether a place lies in a room, also below a hole in its roof. There is a wall or a roof in every direction, and in most of them the roof comes first.
    /// </summary>
    public bool IsRoom(GameMap map, Vector3 ground)
    {
        const int directions = 16, fewestRoofs = 7;
        const float farthest = 7, head = 1.5f, breast = 1.3f;
        Span<Vector3> hits = stackalloc Vector3[directions];
        for (int i = 0; i < directions; i++)
        {
            (float z, float x) = MathF.SinCos(i * MathF.Tau / directions);
            float away = 0;
            while (away <= farthest && HeightAt(ground.X + (x * away), ground.Z + (z * away)) < ground.Y + head)
            {
                away += Cell;
            }

            if (away > farthest)
            {
                return false;
            }

            hits[i] = new Vector3(ground.X + (x * away), ground.Y + breast, ground.Z + (z * away));
        }

        // Somebody can stand below a roof, but not in a wall
        int roofs = 0;
        foreach (Vector3 hit in hits)
        {
            roofs += map.FirstHit(hit, -Vector3.UnitY, 2) is (> 0.9f, _) ? 1 : 0;
        }

        return roofs >= fewestRoofs;
    }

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
