using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Builds what is left around a hole in a wall: the broken edge with bricks, steel bars, torn sheet metal or splinters,
/// plaster that came off, cracks, soot and a heap of rubble. Everything follows from the shape in <see cref="Breach"/> and
/// a fixed number, so all players see the same.
/// </summary>
internal sealed class HoleBuilder
{
    private const float Floor = 0.004f;

    /// <summary>How far the bricks lie behind the plaster.</summary>
    private const float PlasterDepth = 0.02f;

    private static readonly StandardMaterial3D m_Solid = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.95f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    private static readonly StandardMaterial3D m_Steel = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.42f, Metallic = 0.75f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    private static readonly StandardMaterial3D m_Stain = new()
    {
        VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1, SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    private readonly Breach m_Breach;
    private readonly BreachStage m_Stage;
    private readonly GameMap m_Map;
    private readonly SurfaceMap m_Surfaces;
    private readonly Func<string, Material> m_Wall;
    private readonly float m_Away;
    private readonly Random m_Random;
    private readonly WallLine m_Hole;
    private readonly WallLine m_Edge;
    private readonly bool m_Standing;
    private readonly float m_Ground;
    private readonly Dictionary<Material, (List<Vector3> Places, List<Vector3> Normals, List<Color> Colors)> m_Parts = [];

    /// <param name="map">Without any holes.</param>
    /// <param name="surfaces">What can be seen of the map while it is whole.</param>
    /// <param name="wall">Finds the material of a wall by its name.</param>
    /// <param name="away">1 or -1, the side where the parts fly.</param>
    private HoleBuilder(Breach breach, BreachStage stage, GameMap map, SurfaceMap surfaces, Func<string, Material> wall, float away, int number)
    {
        (m_Breach, m_Stage, m_Map, m_Surfaces, m_Wall, m_Away) = (breach, stage, map, surfaces, wall, away < 0 ? -1 : 1);
        m_Random = new Random((number * 977) + (int)stage);
        m_Hole = HoleOf(breach, stage);
        m_Edge = EdgeOf(breach, stage);
        m_Standing = stage == BreachStage.Open && !breach.IsCeiling;
        m_Ground = -breach.HalfSize.Y;
    }

    public static ArrayMesh Create(Breach breach, BreachStage stage, GameMap map, SurfaceMap surfaces, Func<string, Material> wall, float away, int number) =>
        new HoleBuilder(breach, stage, map, surfaces, wall, away, number).Build();

    private static WallLine HoleOf(Breach breach, BreachStage stage)
    {
        (System.Numerics.Vector2 middle, IReadOnlyList<System.Numerics.Vector2> line) = breach.Outline(stage);
        return new WallLine(new Vector2(middle.X, middle.Y), [.. line.Select(point => new Vector2(point.X, point.Y))]);
    }

    /// <summary>Where the surface of the wall ends. Plaster and the skin of concrete break off further than the hole.</summary>
    public static WallLine EdgeOf(Breach breach, BreachStage stage)
    {
        WallLine hole = HoleOf(breach, stage);
        var random = new Random((breach.Variant * 53) + (int)stage + ((int)breach.Kind * 7));
        float floor = -breach.HalfSize.Y + Floor;
        bool standing = stage == BreachStage.Open && !breach.IsCeiling;
        float small = stage == BreachStage.Open ? 1 : 0.55f;
        List<Vector2> points = [];
        if (breach.Kind == BreachKind.Brick)
        {
            const int corners = 52;
            float[] turns = [.. Enumerable.Range(0, 3).Select(_ => random.NextSingle() * Mathf.Tau)];
            for (int i = 0; i < corners; i++)
            {
                float angle = i * Mathf.Tau / corners;
                float reach = new[] { -0.12f, 0, 0.12f }.Max(off => Radius(hole, Vector2.FromAngle(angle + off)));
                float wave = 0.5f + (0.22f * Mathf.Sin((angle * 3) + turns[0])) + (0.18f * Mathf.Sin((angle * 5) + turns[1])) + (0.1f * Mathf.Sin((angle * 9) + turns[2]));
                points.Add(hole.Middle + (Vector2.FromAngle(angle) * (reach + (small * (0.06f + (0.30f * wave) + (0.05f * random.NextSingle()))))));
            }
        }
        else
        {
            foreach (Vector2 point in hole.Points)
            {
                float loose = breach.Kind == BreachKind.Concrete ? small * (0.02f + (0.13f * random.NextSingle() * random.NextSingle())) : 0;
                points.Add(point + ((point - hole.Middle).Normalized() * loose));
            }
        }

        if (standing)
        {
            // Along the ray, so that every ray still meets the line only once.
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 way = points[i] - hole.Middle;
                points[i] = points[i].Y < floor ? hole.Middle + (way * ((floor - hole.Middle.Y) / way.Y)) : points[i];
            }
        }

        return new WallLine(hole.Middle, [.. points]);
    }

    /// <summary>Distance from the middle to the line in one direction.</summary>
    private static float Radius(WallLine line, Vector2 way)
    {
        float result = 0.05f;
        for (int i = 0; i < line.Points.Length; i++)
        {
            Vector2 a = line.Points[i] - line.Middle, b = line.Points[(i + 1) % line.Points.Length] - line.Middle;
            Vector2 edge = b - a;
            float across = way.Cross(edge);
            if (Mathf.Abs(across) < 1e-7f)
            {
                continue;
            }

            float distance = a.Cross(edge) / across, share = a.Cross(way) / across;
            if (distance > 0 && share is >= -0.001f and <= 1.001f)
            {
                result = Mathf.Max(result, distance);
            }
        }

        return result;
    }

    private ArrayMesh Build()
    {
        switch (m_Breach.Kind)
        {
            case BreachKind.Concrete:
                AddBrokenConcrete();
                AddBars();
                AddCracks(m_Standing ? 11 : 8, 0.95f);
                break;
            case BreachKind.Brick:
                AddBricks();
                AddCracks(m_Standing ? 7 : 6, 0.7f);
                break;
            case BreachKind.Sheet:
                AddTornSheet();
                break;
            default:
                AddSplinters();
                break;
        }

        AddSoot();
        AddRubble();
        return ToMesh();
    }

    // Edges ------------------------------------------------------------------------------------------------------

    private void AddBrokenConcrete()
    {
        Material material = m_Wall("base:concrete");
        List<Vector2> line = Finer(m_Edge.Points);
        (float Depth, float Share)[] rows = [(0, 0), (0.13f, 0.75f), (0.34f, 1), (0.62f, 1), (0.86f, 0.75f), (1, 0)];
        var places = new Vector3[line.Count, rows.Length];
        var tones = new float[line.Count, rows.Length];
        for (int i = 0; i < line.Count; i++)
        {
            Vector2 way = (line[i] - m_Edge.Middle).Normalized();
            float outer = line[i].DistanceTo(m_Edge.Middle), inner = Mathf.Min(outer, Radius(m_Hole, way));
            bool low = m_Standing && line[i].Y < m_Ground + 0.01f;
            float front = Face(-1, line[i]), back = Face(1, line[i]);
            for (int row = 0; row < rows.Length; row++)
            {
                bool inside = row > 0 && row < rows.Length - 1;
                float radius = Mathf.Lerp(outer, inner, rows[row].Share) + (inside && !low ? m_Random.NextSingle() * 0.05f : 0);
                float depth = Mathf.Lerp(front, back, rows[row].Depth + (inside ? (m_Random.NextSingle() - 0.5f) * 0.14f : 0));
                Vector2 point = m_Edge.Middle + (way * radius);
                point.Y = low ? line[i].Y : m_Standing ? Mathf.Max(point.Y, m_Ground + Floor) : point.Y;
                places[i, row] = At(point, depth);
                tones[i, row] = inside ? 0.62f + (m_Random.NextSingle() * 0.36f) : 0.9f;
            }
        }

        for (int i = 0; i < line.Count; i++)
        {
            int next = (i + 1) % line.Count;
            Vector3 inwards = Way(m_Edge.Middle - ((line[i] + line[next]) / 2), 0);
            for (int row = 0; row + 1 < rows.Length; row++)
            {
                // Pebbles and mortar: every facet has its own tone.
                Color tone = Grey(tones[i, row], m_Random.NextSingle() < 0.2f ? 0.03f : 0);
                AddTriangle(material, places[i, row], places[next, row], places[next, row + 1], inwards, tone);
                AddTriangle(material, places[i, row], places[next, row + 1], places[i, row + 1], inwards, tone * 0.94f);
            }
        }
    }

    /// <summary>Rusty steel that was inside of the concrete, bent by the blast.</summary>
    private void AddBars()
    {
        float spacing = m_Standing ? 0.27f : 0.2f;
        float longest = m_Standing ? 0.42f : 0.13f;
        float left = m_Hole.Points.Min(point => point.X), right = m_Hole.Points.Max(point => point.X);
        float bottom = m_Hole.Points.Min(point => point.Y), top = m_Hole.Points.Max(point => point.Y);
        for (float y = bottom + 0.14f; y < top; y += spacing)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                Bar(new Vector2(m_Hole.Middle.X, y), new Vector2(side, 0), 0.8f);
            }
        }

        for (float x = left + 0.1f; x < right; x += spacing)
        {
            Bar(new Vector2(x, m_Hole.Middle.Y), new Vector2(0, 1), 1);
            if (!m_Standing)
            {
                Bar(new Vector2(x, m_Hole.Middle.Y), new Vector2(0, -1), 0.8f);
            }
        }

        void Bar(Vector2 from, Vector2 way, float share)
        {
            if (m_Random.NextSingle() < 0.22f || Crossing(m_Hole, from, way) is not Vector2 end)
            {
                return;
            }

            float length = longest * share * (0.25f + (0.75f * m_Random.NextSingle()));
            float depth = (m_Random.NextSingle() - 0.5f) * m_Breach.HalfDepth * 0.9f;
            float bend = m_Random.NextSingle() * 1.5f, aside = (m_Random.NextSingle() - 0.5f) * 1.2f;
            var across = new Vector2(-way.Y, way.X);
            List<Vector3> path = [];
            const int parts = 7;
            Vector2 point = end + (way * 0.07f);
            float along = -0.07f;
            for (int i = 0; i <= parts; i++)
            {
                path.Add(At(point, depth));
                float step = (length + 0.07f) / parts;
                along += step;
                float turn = Mathf.Clamp(along / length, 0, 1);
                float angle = bend * turn;
                point += ((-way * Mathf.Cos(angle)) + (across * aside * turn * 0.5f) + (Vector2.Down * turn * -0.12f)) * step;
                depth += m_Away * Mathf.Sin(angle) * step;
            }

            AddTube(path, 0.0075f, new Color(0.36f, 0.2f, 0.12f) * (0.75f + (m_Random.NextSingle() * 0.4f)));
        }
    }

    private void AddBricks()
    {
        Material bricks = m_Wall("base:brick");
        // Plaster came off here. What is below lies a little deeper, with a visible edge all around.
        foreach (int side in new[] { -1, 1 })
        {
            Vector3 outwards = Way(Vector2.Zero, side);
            foreach ((Vector2 a, Vector2 b, Vector2 c) in Between(m_Hole, m_Edge))
            {
                AddTriangle(bricks, Deeper(a), Deeper(b), Deeper(c), outwards, Colors.White);
            }

            for (int i = 0; i < m_Edge.Points.Length; i++)
            {
                Vector2 a = m_Edge.Points[i], b = m_Edge.Points[(i + 1) % m_Edge.Points.Length];
                Vector3 inwards = Way(m_Edge.Middle - ((a + b) / 2), 0);
                Color tone = Grey(0.8f + (m_Random.NextSingle() * 0.12f), 0.06f);
                // The plaster is thicker than it looks from the front, and it crumbles towards the bricks.
                AddQuad(m_Solid, At(a, Face(side, a)), At(b, Face(side, b)), Deeper(b + ((m_Edge.Middle - b).Normalized() * 0.012f)), Deeper(a + ((m_Edge.Middle - a).Normalized() * 0.012f)), inwards, tone);
            }

            Vector3 Deeper(Vector2 point) => At(point, Face(side, point) - (side * PlasterDepth));
        }

        // Mortar inside of the wall
        for (int i = 0; i < m_Hole.Points.Length; i++)
        {
            Vector2 a = m_Hole.Points[i], b = m_Hole.Points[(i + 1) % m_Hole.Points.Length];
            float front = Face(-1, a) + PlasterDepth, back = Face(1, a) - PlasterDepth;
            AddQuad(m_Solid, At(a, front), At(b, front), At(b, back), At(a, back), Way(m_Hole.Middle - ((a + b) / 2), 0), Grey(0.5f, 0.05f));
        }

        // Bricks that stick out of it, two or more behind each other
        float thickness = Face(1, m_Edge.Points[0]) - Face(-1, m_Edge.Points[0]) - (PlasterDepth * 2);
        int rows = Math.Max(1, Mathf.RoundToInt(thickness / 0.125f));
        for (int i = 0; i < m_Hole.Points.Length; i++)
        {
            Vector2 a = m_Hole.Points[i], b = m_Hole.Points[(i + 1) % m_Hole.Points.Length];
            bool upright = Mathf.Abs(a.X - b.X) < 0.002f;
            Vector2 middle = (a + b) / 2;
            if (m_Standing && !upright && middle.Y < m_Ground + 0.05f)
            {
                continue;
            }

            for (int row = 0; row < rows; row++)
            {
                float depth = Face(-1, a) + PlasterDepth + (thickness * (row + 0.5f) / rows);
                float deep = (thickness / rows) - 0.01f;
                if (upright)
                {
                    float side = Mathf.Sign(a.X - m_Hole.Middle.X);
                    float loose = m_Random.NextSingle();
                    float over = loose < 0.18f ? -0.03f : loose > 0.75f ? 0.045f + (m_Random.NextSingle() * 0.05f) : m_Random.NextSingle() * 0.03f;
                    Brick(new Vector2(a.X + (side * ((0.24f / 2) - over)), middle.Y), depth, new Vector3(0.24f, Mathf.Abs(a.Y - b.Y) - 0.011f, deep), 0.05f);
                }
                else
                {
                    int count = Math.Max(1, Mathf.RoundToInt(Mathf.Abs(a.X - b.X) / Breach.HalfBrick));
                    float side = Mathf.Sign(middle.Y - m_Hole.Middle.Y);
                    for (int part = 0; part < count; part++)
                    {
                        if (m_Random.NextSingle() < 0.12f)
                        {
                            continue;
                        }

                        float x = Mathf.Lerp(a.X, b.X, (part + 0.5f) / count);
                        Brick(new Vector2(x, middle.Y + (side * (0.036f - (m_Random.NextSingle() * 0.022f)))), depth, new Vector3((Mathf.Abs(a.X - b.X) / count) - 0.011f, 0.072f, deep), 0.07f);
                    }
                }
            }
        }

        void Brick(Vector2 point, float depth, Vector3 size, float turn) =>
            AddBox(m_Solid, point, depth, size, new Vector3(Loose(turn), Loose(turn), Loose(turn)), BrickTone());
    }

    private void AddTornSheet()
    {
        // Inside of a hollow wall it is dark, with a frame in between.
        float reach = m_Standing ? 0.42f : 0.2f;
        float around = Finer(m_Hole.Points).Count;
        foreach (int side in new[] { -1, 1 })
        {
            for (int i = 0; i < m_Hole.Points.Length; i++)
            {
                Vector2 a = m_Hole.Points[i], b = m_Hole.Points[(i + 1) % m_Hole.Points.Length];
                if (m_Standing && a.Y < m_Ground + 0.02f && b.Y < m_Ground + 0.02f)
                {
                    continue;
                }

                AddQuad(m_Steel, At(a, Face(side, a)), At(b, Face(side, b)), At(b, Face(side, b) - (side * 0.05f)), At(a, Face(side, a) - (side * 0.05f)), Way(m_Hole.Middle - ((a + b) / 2), 0), Grey(0.26f, 0));
            }
        }

        for (int i = 0; i < m_Hole.Points.Length; i++)
        {
            Vector2 a = m_Hole.Points[i], b = m_Hole.Points[(i + 1) % m_Hole.Points.Length];
            AddQuad(m_Solid, At(a, Face(-1, a) + 0.05f), At(b, Face(-1, b) + 0.05f), At(b, Face(1, b) - 0.05f), At(a, Face(1, a) - 0.05f), Way(m_Hole.Middle - ((a + b) / 2), 0), Grey(0.12f, 0.02f));
        }

        // Flaps between long tears, rolled up to the side where the blast went.
        foreach (int side in new[] { -1, 1 })
        {
            int first = 0;
            while (first < m_Hole.Points.Length)
            {
                int count = Math.Min(2 + m_Random.Next(4), m_Hole.Points.Length - first);
                Flap(side, first, count, reach * (0.45f + (0.65f * m_Random.NextSingle())), 1.1f + (m_Random.NextSingle() * 1.7f));
                first += count;
            }
        }

        void Flap(int side, int first, int count, float length, float bend)
        {
            Vector2[] root = [.. Enumerable.Range(first, count + 1).Select(i => m_Hole.Points[i % m_Hole.Points.Length])];
            if (m_Standing && root.All(point => point.Y < m_Ground + 0.03f))
            {
                return;
            }

            Vector2 middle = (root[0] + root[^1]) / 2;
            Vector2 way = (m_Hole.Middle - middle).Normalized();
            float tip = (m_Random.NextSingle() - 0.5f) * 0.8f;
            const int steps = 7;
            Vector3[]? before = null;
            Vector2 offset = Vector2.Zero;
            float depth = 0, tone = 0.36f + (m_Random.NextSingle() * 0.16f);
            for (int step = 0; step <= steps; step++)
            {
                float share = step / (float)steps;
                float narrow = 1 - (share * share * 0.92f);
                Vector3[] now = [.. root.Select((point, i) =>
                {
                    Vector2 place = middle + ((point - middle) * narrow) + ((root[^1] - root[0]) * tip * share * 0.4f);
                    // Waves, because metal never bends evenly
                    float wave = Mathf.Sin((i * 1.9f) + (first * 0.7f)) * 0.018f * share;
                    return At(ToFloor(place + offset), Face(side, point) + depth + wave);
                })];
                if (before is not null)
                {
                    for (int i = 0; i + 1 < now.Length; i++)
                    {
                        // Bare metal at the torn end, burnt paint near the wall
                        AddQuad(m_Steel, before[i], before[i + 1], now[i + 1], now[i], Way(way, m_Away * -side), Grey(Mathf.Lerp(tone * 0.55f, tone * 1.3f, share), -0.01f));
                    }
                }

                before = now;
                float angle = bend * (share + (0.5f / steps));
                offset += way * Mathf.Cos(angle) * length / steps;
                depth += m_Away * Mathf.Sin(angle) * length / steps;
            }
        }
    }

    private void AddSplinters()
    {
        float board = Mathf.Min(0.035f, m_Breach.HalfDepth);
        for (int i = 0; i < m_Hole.Points.Length; i++)
        {
            Vector2 a = m_Hole.Points[i], b = m_Hole.Points[(i + 1) % m_Hole.Points.Length];
            Vector3 inwards = Way(m_Hole.Middle - ((a + b) / 2), 0);
            // Boards on both sides, and air or a post between them
            foreach (int side in new[] { -1, 1 })
            {
                AddQuad(m_Solid, At(a, Face(side, a)), At(b, Face(side, b)), At(b, Face(side, b) - (side * board)), At(a, Face(side, a) - (side * board)), inwards, Fresh());
            }

            AddQuad(m_Solid, At(a, Face(-1, a) + board), At(b, Face(-1, b) + board), At(b, Face(1, b) - board), At(a, Face(1, a) - board), inwards, new Color(0.17f, 0.12f, 0.08f));
            bool acrossGrain = Mathf.Abs(a.Y - b.Y) < 0.002f;
            if (!acrossGrain || (m_Standing && a.Y < m_Ground + 0.03f))
            {
                continue;
            }

            // Long pointed fibres where a plank is broken
            float down = Mathf.Sign(m_Hole.Middle.Y - a.Y);
            foreach (int side in new[] { -1, 1 })
            {
                float x = Mathf.Min(a.X, b.X), end = Mathf.Max(a.X, b.X);
                while (x < end - 0.005f)
                {
                    float width = Mathf.Min(0.012f + (m_Random.NextSingle() * 0.03f), end - x);
                    float longer = (m_Standing ? 0.3f : 0.12f) * m_Random.NextSingle() * m_Random.NextSingle();
                    float lean = m_Away * longer * m_Random.NextSingle() * 0.7f;
                    float face = Face(side, a), inner = face - (side * board);
                    var tip = new Vector2(x + (width * m_Random.NextSingle()), a.Y + (down * (0.012f + longer)));
                    Vector3 point = At(tip, ((face + inner) / 2) + lean);
                    Vector3 frontLeft = At(new Vector2(x, a.Y), face), frontRight = At(new Vector2(x + width, a.Y), face);
                    Vector3 backLeft = At(new Vector2(x, a.Y), inner), backRight = At(new Vector2(x + width, a.Y), inner);
                    Color tone = Fresh();
                    AddTriangle(m_Solid, frontLeft, frontRight, point, Way(Vector2.Zero, side), tone);
                    AddTriangle(m_Solid, backLeft, backRight, point, Way(Vector2.Zero, -side), tone * 0.8f);
                    AddTriangle(m_Solid, frontLeft, backLeft, point, Way(Vector2.Left, 0), tone * 0.9f);
                    AddTriangle(m_Solid, frontRight, backRight, point, Way(Vector2.Right, 0), tone * 0.9f);
                    x += width;
                }
            }
        }

        if (m_Standing)
        {
            // Nothing was below the wall in the model.
            AddQuad(m_Solid, Low(-1, -1), Low(1, -1), Low(1, 1), Low(-1, 1), Way(Vector2.Down * -1, 0), new Color(0.2f, 0.15f, 0.1f));
        }

        Vector3 Low(int along, int side) => At(new Vector2(along < 0 ? m_Hole.Points.Min(point => point.X) : m_Hole.Points.Max(point => point.X), m_Ground + Floor), side * m_Breach.HalfDepth);
    }

    // On the wall around it --------------------------------------------------------------------------------------

    /// <summary>Thin dark lines that begin at the hole and get finer. They end where the wall ends.</summary>
    private void AddCracks(int count, float longest)
    {
        foreach (int side in new[] { -1, 1 })
        {
            for (int i = 0; i < count; i++)
            {
                float angle = (i + (m_Random.NextSingle() * 0.8f)) * Mathf.Tau / count;
                Vector2 way = Vector2.FromAngle(angle);
                Vector2 start = m_Edge.Middle + (way * (Radius(m_Edge, way) - 0.01f));
                if (!m_Standing || start.Y > m_Ground + 0.1f)
                {
                    Crack(side, start, angle, longest * (0.35f + (0.65f * m_Random.NextSingle())), 0.007f + (m_Random.NextSingle() * 0.006f), true);
                }
            }
        }

        void Crack(int side, Vector2 from, float angle, float length, float width, bool branches)
        {
            float gone = 0;
            float turn = angle;
            while (gone < length)
            {
                float step = 0.05f + (m_Random.NextSingle() * 0.08f);
                turn = Mathf.Lerp(turn, angle, 0.5f) + ((m_Random.NextSingle() - 0.5f) * 1.3f);
                Vector2 to = from + (Vector2.FromAngle(turn) * step);
                if (OnWall(side, from) is not float here || OnWall(side, to) is not float there || (m_Standing && to.Y < m_Ground + 0.02f))
                {
                    return;
                }

                Vector2 aside = (to - from).Orthogonal().Normalized() * width / 2;
                float now = 1 - (gone / length), then = Mathf.Max(0.04f, 1 - ((gone + step) / length));
                float lift = side * 0.0025f;
                AddQuad(m_Stain, At(from - (aside * now), here + lift), At(from + (aside * now), here + lift), At(to + (aside * then), there + lift), At(to - (aside * then), there + lift), Way(Vector2.Zero, side), new Color(0.07f, 0.065f, 0.06f, 0.9f));
                if (branches && m_Random.NextSingle() < 0.16f)
                {
                    Crack(side, to, turn + (m_Random.NextSingle() < 0.5f ? -0.9f : 0.9f), (length - gone) * 0.45f, width * now * 0.6f, false);
                }

                (gone, from) = (gone + step, to);
            }
        }
    }

    private void AddSoot()
    {
        const int corners = 40, rings = 5;
        float reach = m_Standing || m_Breach.IsCeiling ? 0.75f : 0.4f;
        foreach (int side in new[] { -1, 1 })
        {
            // The side of the explosion is blacker.
            float dark = side == (int)m_Away ? 0.28f : 0.62f;
            var places = new (Vector3 Place, float Alpha)?[corners, rings + 1];
            for (int i = 0; i < corners; i++)
            {
                Vector2 way = Vector2.FromAngle(i * Mathf.Tau / corners);
                float start = Radius(m_Edge, way), far = reach * (0.6f + (0.4f * Mathf.Sin((i * 0.9f) + m_Breach.Variant)) + (m_Random.NextSingle() * 0.25f));
                for (int ring = 0; ring <= rings; ring++)
                {
                    float share = ring / (float)rings;
                    Vector2 point = ToFloor(m_Edge.Middle + (way * (start + 0.002f + (Mathf.Max(far, 0.12f) * share))));
                    places[i, ring] = OnWall(side, point) is float depth ? (At(point, depth + (side * 0.0018f)), dark * Mathf.Pow(1 - share, 1.6f)) : null;
                }
            }

            for (int i = 0; i < corners; i++)
            {
                for (int ring = 0; ring < rings; ring++)
                {
                    int next = (i + 1) % corners;
                    if (places[i, ring] is { } a && places[next, ring] is { } b && places[next, ring + 1] is { } c && places[i, ring + 1] is { } d)
                    {
                        AddQuad(m_Stain, a.Place, b.Place, c.Place, d.Place, Way(Vector2.Zero, side), Black(a.Alpha), Black(b.Alpha), Black(c.Alpha), Black(d.Alpha));
                    }
                }
            }
        }

        static Color Black(float alpha) => new(0.055f, 0.05f, 0.045f, alpha);
    }

    // On the ground ----------------------------------------------------------------------------------------------

    private void AddRubble()
    {
        int count = (m_Stage == BreachStage.Open ? 75 : 16) * (m_Breach.Kind is BreachKind.Sheet or BreachKind.Wood ? 2 : 3) / 3;
        float width = m_Stage == BreachStage.Open ? m_Breach.HalfSize.X : 0.4f;
        for (int i = 0; i < count; i++)
        {
            // Most of it lies on the far side, a part falls back.
            float side = m_Random.NextSingle() < 0.68f ? m_Away : -m_Away;
            float far = Mathf.Pow(m_Random.NextSingle(), 1.7f) * (m_Stage == BreachStage.Open ? 2.1f : 1.1f);
            float size = Mathf.Lerp(0.2f, 0.035f, Mathf.Pow(m_Random.NextSingle(), 0.45f)) * (far > 1.2f ? 0.6f : 1);
            var point = new Vector2(m_Hole.Middle.X + (width * (1 + (far * 0.35f)) * ((m_Random.NextSingle() + m_Random.NextSingle()) - 1)), m_Breach.IsCeiling ? (m_Random.NextSingle() - 0.5f) * 2.2f : 0.1f);
            Vector3 above = m_Breach.IsCeiling ? At(point, -m_Breach.HalfDepth - 0.1f) : At(point, side * (far + (m_Stage == BreachStage.Open ? 0 : m_Breach.HalfDepth + 0.05f)));
            // Inside of the wall itself the map without holes knows no ground, but it is as high as beside it.
            bool within = !m_Breach.IsCeiling && far < m_Breach.HalfDepth + 0.03f;
            float ground = within ? At(new Vector2(0, m_Ground), 0).Y : GroundBelow(above) ?? float.NaN;
            if (float.IsNaN(ground))
            {
                continue;
            }

            Vector3 place = new(above.X, ground, above.Z);
            var turn = new Basis(Vector3.Up, m_Random.NextSingle() * Mathf.Tau);
            switch (m_Breach.Kind)
            {
                case BreachKind.Brick when size > 0.07f:
                    turn *= new Basis(new Vector3(1, 0, 0.4f).Normalized(), Loose(0.5f) + (m_Random.NextSingle() < 0.25f ? 1.5f : 0));
                    float part = m_Random.NextSingle() < 0.55f ? 0.24f : 0.12f;
                    AddBox(m_Solid, place + (Vector3.Up * 0.035f), turn, new Vector3(part, 0.071f, 0.115f), BrickTone());
                    break;
                case BreachKind.Sheet:
                    turn *= new Basis(Vector3.Right, Loose(0.35f));
                    AddScrap(place + (Vector3.Up * 0.025f), turn, size * 1.5f);
                    break;
                case BreachKind.Wood:
                    turn *= new Basis(Vector3.Right, Loose(0.16f));
                    AddBox(m_Solid, place + (Vector3.Up * 0.018f), turn, new Vector3(0.02f + (size * 0.35f), 0.022f, size * (2.5f + (m_Random.NextSingle() * 2.5f))), Fresh());
                    break;
                default:
                    AddStone(place + (Vector3.Up * size * 0.22f), turn, size, Grey(0.5f + (m_Random.NextSingle() * 0.22f), 0.03f));
                    break;
            }
        }

        // Crumbs and dust below everything
        if (m_Breach.Kind is BreachKind.Concrete or BreachKind.Brick)
        {
            for (int i = 0; i < count * 2; i++)
            {
                float side = m_Random.NextSingle() < 0.6f ? m_Away : -m_Away;
                Vector2 point = new(m_Hole.Middle.X + (width * 1.5f * ((m_Random.NextSingle() + m_Random.NextSingle()) - 1)), m_Breach.IsCeiling ? Loose(2.4f) : 0.1f);
                float far = m_Breach.HalfDepth + 0.05f + (Mathf.Pow(m_Random.NextSingle(), 1.5f) * 2);
                Vector3 above = At(point, m_Breach.IsCeiling ? -m_Breach.HalfDepth - 0.1f : side * far);
                if (GroundBelow(above) is float ground)
                {
                    float size = 0.012f + (m_Random.NextSingle() * 0.026f);
                    AddStone(new Vector3(above.X, ground + (size * 0.25f), above.Z), new Basis(Vector3.Up, m_Random.NextSingle() * Mathf.Tau), size,
                        m_Breach.Kind == BreachKind.Brick && m_Random.NextSingle() < 0.5f ? BrickTone() : Grey(0.55f + (m_Random.NextSingle() * 0.2f), 0.04f));
                }
            }
        }
    }

    private float? GroundBelow(Vector3 above) =>
        m_Map.FirstHit(new System.Numerics.Vector3(above.X, above.Y, above.Z), -System.Numerics.Vector3.UnitY, m_Breach.IsCeiling ? 8 : (above.Y - At(new Vector2(0, m_Ground), 0).Y) + 0.6f) is (float distance, _) ? above.Y - distance : null;

    private void AddStone(Vector3 middle, Basis turn, float size, Color color)
    {
        // A block with eight random corners
        var corners = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
            corners[i] = middle + (turn * (corner * new Vector3(0.62f, 0.36f, 0.46f) * size * (0.62f + (m_Random.NextSingle() * 0.5f))));
        }

        AddBlock(m_Solid, corners, middle, color);
    }

    private void AddScrap(Vector3 middle, Basis turn, float size)
    {
        Vector3 Corner(float x, float z) => middle + (turn * new Vector3(x * size * (0.6f + (m_Random.NextSingle() * 0.5f)), (m_Random.NextSingle() - 0.3f) * size * 0.25f, z * size * (0.5f + (m_Random.NextSingle() * 0.4f))));
        AddQuad(m_Steel, Corner(-1, -1), Corner(1, -1), Corner(1, 1), Corner(-1, 1), Vector3.Up, Grey(0.34f + (m_Random.NextSingle() * 0.22f), -0.01f));
    }

    // Geometry ---------------------------------------------------------------------------------------------------

    private Vector3 At(Vector2 point, float depth) => WallCutter.ToMap(m_Breach, point, depth);

    /// <summary>A direction, not a place.</summary>
    private Vector3 Way(Vector2 way, float depth) => At(way, depth) - At(Vector2.Zero, 0);

    private Vector2 ToFloor(Vector2 point) => m_Standing ? new Vector2(point.X, Mathf.Max(point.Y, m_Ground + Floor)) : point;

    /// <summary>How far the visible wall reaches to one side. The collision may be a little thicker.</summary>
    private float Face(int side, Vector2 point) => OnWall(side, point) ?? side * m_Breach.HalfDepth;

    private float? OnWall(int side, Vector2 point)
    {
        float start = m_Breach.HalfDepth + WallCutter.Margin;
        System.Numerics.Vector3 from = m_Breach.ToMap(new System.Numerics.Vector2(point.X, point.Y), side * start);
        System.Numerics.Vector3 way = m_Breach.ToMap(default, -side) - m_Breach.ToMap(default, 0);
        return m_Surfaces.Hit(from, way, start * 0.98f) is float distance ? side * (start - distance) : null;
    }

    private static List<Vector2> Finer(Vector2[] points)
    {
        List<Vector2> result = [];
        for (int i = 0; i < points.Length; i++)
        {
            result.Add(points[i]);
            result.Add((points[i] + points[(i + 1) % points.Length]) / 2);
        }

        return result;
    }

    /// <summary>The band between two lines around the same middle, as triangles.</summary>
    private static IEnumerable<(Vector2, Vector2, Vector2)> Between(WallLine inner, WallLine outer)
    {
        List<float> angles = [.. inner.Points.Concat(outer.Points).Select(point => Mathf.PosMod((point - inner.Middle).Angle(), Mathf.Tau)).Order()];
        for (int i = 0; i < angles.Count; i++)
        {
            float from = angles[i], to = i + 1 < angles.Count ? angles[i + 1] : angles[0] + Mathf.Tau;
            if (to - from < 1e-5f)
            {
                continue;
            }

            // A little inside of both ends, because the line may jump exactly there.
            Vector2 first = Vector2.FromAngle(from + 1e-5f), second = Vector2.FromAngle(to - 1e-5f);
            Vector2 a = inner.Middle + (first * Radius(inner, first)), b = inner.Middle + (second * Radius(inner, second));
            Vector2 c = inner.Middle + (second * Radius(outer, second)), d = inner.Middle + (first * Radius(outer, first));
            yield return (a, b, c);
            yield return (a, c, d);
        }
    }

    private static Vector2? Crossing(WallLine line, Vector2 from, Vector2 way)
    {
        Vector2? result = null;
        float best = float.MaxValue;
        for (int i = 0; i < line.Points.Length; i++)
        {
            Vector2 a = line.Points[i], edge = line.Points[(i + 1) % line.Points.Length] - a;
            float across = way.Cross(edge);
            if (Mathf.Abs(across) < 1e-7f)
            {
                continue;
            }

            float distance = (a - from).Cross(edge) / across, share = (a - from).Cross(way) / across;
            if (distance > 0.02f && share is >= 0 and <= 1 && distance < best)
            {
                (best, result) = (distance, from + (way * distance));
            }
        }

        return result;
    }

    private float Loose(float amount) => (m_Random.NextSingle() - 0.5f) * amount;

    private static Color Grey(float light, float warm) => new(light + warm, light + (warm * 0.4f), light - (warm * 0.5f));

    private Color BrickTone()
    {
        float tone = 0.72f + (m_Random.NextSingle() * 0.42f);
        return m_Random.NextSingle() < 0.12f ? Grey(0.62f * tone, 0.05f) : new Color(0.52f * tone, 0.27f * tone, 0.19f * tone);
    }

    private Color Fresh()
    {
        float tone = 0.7f + (m_Random.NextSingle() * 0.4f);
        return new Color(0.72f * tone, 0.53f * tone, 0.33f * tone);
    }

    private void AddTube(List<Vector3> path, float radius, Color color)
    {
        const int sides = 6;
        Vector3[]? before = null;
        for (int i = 0; i < path.Count; i++)
        {
            Vector3 way = (path[Math.Min(i + 1, path.Count - 1)] - path[Math.Max(i - 1, 0)]).Normalized();
            Vector3 one = way.Cross(Mathf.Abs(way.Y) > 0.8f ? Vector3.Right : Vector3.Up).Normalized(), two = way.Cross(one);
            Vector3[] now = [.. Enumerable.Range(0, sides).Select(side => path[i] + (((one * Mathf.Cos(side * Mathf.Tau / sides)) + (two * Mathf.Sin(side * Mathf.Tau / sides))) * radius))];
            for (int side = 0; before is not null && side < sides; side++)
            {
                int next = (side + 1) % sides;
                AddQuad(m_Solid, before[side], before[next], now[next], now[side], ((now[side] + now[next]) / 2) - path[i], color);
            }

            before = now;
        }
    }

    private void AddBox(Material material, Vector2 point, float depth, Vector3 size, Vector3 turn, Color color)
    {
        Vector3 along = Way(Vector2.Right, 0), up = Way(new Vector2(0, 1), 0), through = Way(Vector2.Zero, 1);
        AddBox(material, At(point, depth), new Basis(along, up, through) * Basis.FromEuler(turn), size, color);
    }

    private void AddBox(Material material, Vector3 middle, Basis turn, Vector3 size, Color color)
    {
        var corners = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            corners[i] = middle + (turn * (new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? -0.5f : 0.5f, (i & 4) == 0 ? -0.5f : 0.5f) * size));
        }

        AddBlock(material, corners, middle, color);
    }

    private void AddBlock(Material material, Vector3[] corners, Vector3 middle, Color color)
    {
        foreach ((int a, int b, int c, int d) in new[] { (0, 1, 3, 2), (4, 5, 7, 6), (0, 1, 5, 4), (2, 3, 7, 6), (0, 2, 6, 4), (1, 3, 7, 5) })
        {
            AddQuad(material, corners[a], corners[b], corners[c], corners[d], ((corners[a] + corners[c]) / 2) - middle, color);
        }
    }

    private void AddQuad(Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outwards, Color color) => AddQuad(material, a, b, c, d, outwards, color, color, color, color);

    private void AddQuad(Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outwards, Color first, Color second, Color third, Color fourth)
    {
        AddTriangle(material, a, b, c, outwards, first, second, third);
        AddTriangle(material, a, c, d, outwards, first, third, fourth);
    }

    private void AddTriangle(Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 outwards, Color color) => AddTriangle(material, a, b, c, outwards, color, color, color);

    private void AddTriangle(Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 outwards, Color first, Color second, Color third)
    {
        Vector3 normal = (b - a).Cross(c - a);
        if (normal.LengthSquared() < 1e-14f)
        {
            return;
        }

        normal = normal.Normalized();
        // The engine draws triangles that turn clockwise.
        if (normal.Dot(outwards) > 0)
        {
            (b, c, second, third) = (c, b, third, second);
        }
        else
        {
            normal = -normal;
        }

        if (!m_Parts.TryGetValue(material, out var part))
        {
            m_Parts[material] = part = ([], [], []);
        }

        part.Places.AddRange([a, b, c]);
        part.Normals.AddRange([normal, normal, normal]);
        part.Colors.AddRange([first, second, third]);
    }

    private ArrayMesh ToMesh()
    {
        var mesh = new ArrayMesh();
        foreach ((Material material, (List<Vector3> places, List<Vector3> normals, List<Color> colors)) in m_Parts)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = places.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
        }

        return mesh;
    }
}
