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
internal sealed partial class HoleBuilder
{
    /// <summary>What is the same for all holes of a map.</summary>
    /// <param name="Broken">The inside of concrete.</param>
    /// <param name="Grain">Rough and bright, the color comes from the corners.</param>
    /// <param name="Crumbs">Small bits of brick in dust.</param>
    /// <param name="Tones">Colors of single bricks in the picture of the wall. Calculated by whoever needs them first.</param>
    public sealed record Materials(Material Concrete, Material Brick, Material Broken, Material Grain, Material Crumbs, Lazy<Color[]> Tones);

    /// <summary>Bare bricks get a little less light than a clean wall, in holes and wherever plaster came off.</summary>
    public static readonly Color BareBrick = new(0.84f, 0.8f, 0.78f);

    /// <summary>What the outside of a wall is covered with.</summary>
    public sealed record Paint(Material Material, Color Tint);

    /// <summary>The finished corners of all triangles, by material.</summary>
    /// <param name="Loose">Pieces that fly out of the wall first, as they lie in the end.</param>
    /// <param name="Rubble">What lies on the ground from the beginning: the heap, dust and crumbs.</param>
    public sealed record Shape(IReadOnlyList<Part> Parts, IReadOnlyList<Part> Loose, IReadOnlyList<Part> Rubble, IReadOnlyList<Piece> Pieces);

    public sealed record Part(Material Material, Vector3[] Places, Vector3[] Normals, Color[] Colors);

    internal const float Floor = 0.004f;

    /// <summary>How far the bricks lie behind the plaster.</summary>
    private const float PlasterDepth = 0.02f;

    /// <summary>Corners of the edge from one tear in sheet metal to the next.</summary>
    private const int PetalPoints = 4;

    private static readonly StandardMaterial3D m_Solid = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.95f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    private static readonly StandardMaterial3D m_Steel = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.42f, Metallic = 0.75f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    private static readonly StandardMaterial3D m_Bare = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.5f, Metallic = 0.6f };
    private static readonly StandardMaterial3D m_Stain = new()
    {
        VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1, SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, RenderPriority = MarkLayer.PaintedOrder,
    };

    private readonly Breach m_Breach;
    private readonly BreachStage m_Stage;
    private readonly GameMap m_Map;
    private readonly SurfaceMap m_Surfaces;
    private readonly Materials m_Materials;
    private readonly Paint? m_Skin;
    private readonly float m_Away;
    private readonly Random m_Random;
    private readonly WallLine m_Hole;
    private readonly WallLine m_Edge;
    private readonly bool m_Standing;
    private readonly float m_Ground;
    private readonly Dictionary<Material, (List<Vector3> Places, List<Vector3> Normals, List<Color> Colors)> m_Parts = [];
    private readonly Dictionary<Material, (List<Vector3> Places, List<Vector3> Normals, List<Color> Colors)> m_Loose = [];
    private readonly Dictionary<Material, (List<Vector3> Places, List<Vector3> Normals, List<Color> Colors)> m_Rubble = [];
    private Dictionary<Material, (List<Vector3> Places, List<Vector3> Normals, List<Color> Colors)> m_Target;

    /// <param name="map">Without any holes.</param>
    /// <param name="surfaces">What can be seen of the map while it is whole.</param>
    /// <param name="skin">What most of the wall is painted with.</param>
    /// <param name="away">1 or -1, the side where the parts fly.</param>
    private HoleBuilder(Breach breach, BreachStage stage, GameMap map, SurfaceMap surfaces, Materials materials, Paint? skin, float away, int number)
    {
        (m_Breach, m_Stage, m_Map, m_Surfaces, m_Materials, m_Skin, m_Away) = (breach, stage, map, surfaces, materials, skin, away < 0 ? -1 : 1);
        m_Target = m_Parts;
        m_Random = new Random((number * 977) + (int)stage);
        m_Hole = HoleOf(breach, stage);
        m_Edge = EdgeOf(breach, stage);
        m_Standing = stage == BreachStage.Open && !breach.IsCeiling;
        m_Ground = -breach.HalfSize.Y;
    }

    /// <summary>Does not touch anything of the engine that is shared, so it may run in the background.</summary>
    public static Shape Create(Breach breach, BreachStage stage, GameMap map, SurfaceMap surfaces, Materials materials, Paint? skin, float away, int number) =>
        new HoleBuilder(breach, stage, map, surfaces, materials, skin, away, number).Build();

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
            const int corners = 132;
            var seed = new Vector3(0, 0, (breach.Variant * 11.3f) + ((int)stage * 3.7f));
            for (int i = 0; i < corners; i++)
            {
                float angle = i * Mathf.Tau / corners;
                float reach = new[] { -0.12f, 0, 0.12f }.Max(off => Radius(hole, Vector2.FromAngle(angle + off)));
                Vector2 point = hole.Middle + (Vector2.FromAngle(angle) * reach);
                var place = new Vector3(point.X, point.Y, 0);
                // Large pieces came off as a whole, with sharp small corners in between.
                float large = 0.5f + (0.75f * Fracture.Noise((place * 2.3f) + seed)), small1 = Fracture.Ridges((place * 7) + seed), small2 = Fracture.Noise((place * 24) + seed);
                points.Add(hole.Middle + (Vector2.FromAngle(angle) * (reach + (small * (0.035f + (0.24f * Mathf.Clamp(large, 0, 1)) + (0.075f * small1) + (0.014f * small2))))));
            }
        }
        else if (breach.Kind == BreachKind.Sheet)
        {
            // Every tear is a long pointed cut into the wall, and between two of them stands a petal.
            int corners = PetalPoints * (stage == BreachStage.Open ? 10 : 7);
            for (int i = 0; i < corners; i++)
            {
                bool tear = i % PetalPoints == 0;
                float angle = (i + (tear ? (random.NextSingle() - 0.5f) * 1.5f : 0)) * Mathf.Tau / corners;
                float reach = new[] { -0.07f, 0, 0.07f }.Max(off => Radius(hole, Vector2.FromAngle(angle + off)));
                points.Add(hole.Middle + (Vector2.FromAngle(angle) * (reach + (small * (tear ? 0.06f + (0.17f * random.NextSingle()) : 0.015f * random.NextSingle())))));
            }
        }
        else
        {
            // Concrete loses whole flakes: long pieces of the same width with small teeth, then a jump.
            bool concrete = breach.Kind == BreachKind.Concrete;
            var seed = new Vector3(0, 0, (breach.Variant * 9.1f) + ((int)stage * 5.3f));
            foreach (Vector2 point in concrete ? Finer(hole.Points, 0.045f) : [.. hole.Points])
            {
                var place = new Vector3(point.X, point.Y, 0);
                float flake = Mathf.Clamp((Fracture.Noise((place * 3.4f) + seed) * 1.6f) + 0.25f, 0, 1);
                float loose = concrete ? small * (0.012f + (0.17f * flake * flake) + (0.05f * Fracture.Ridges((place * 9) + seed)) + (0.012f * random.NextSingle())) : 0;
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

    private Shape Build()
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
        m_Target = m_Rubble;
        AddRubble();
        m_Target = m_Parts;
        return new Shape(ToParts(m_Parts), ToParts(m_Loose), ToParts(m_Rubble), m_Pieces);

        static Part[] ToParts(Dictionary<Material, (List<Vector3> Places, List<Vector3> Normals, List<Color> Colors)> parts) =>
            [.. parts.Select(part => new Part(part.Key, [.. part.Value.Places], [.. part.Value.Normals], [.. part.Value.Colors]))];
    }

    // Edges ------------------------------------------------------------------------------------------------------

    /// <summary>
    /// The inside of the concrete. It breaks around its pebbles, so there are hollows and ridges of every size, and towards
    /// both outsides it breaks away like a funnel.
    /// </summary>
    private void AddBrokenConcrete()
    {
        List<Vector2> line = Finer(m_Edge.Points, 0.05f);
        float thickness = Mathf.Abs(Face(1, line[0]) - Face(-1, line[0]));
        int rows = Mathf.Clamp(Mathf.RoundToInt(thickness / 0.035f), 5, 11);
        var places = new Vector3[line.Count, rows + 1];
        var tones = new Color[line.Count, rows + 1];
        for (int i = 0; i < line.Count; i++)
        {
            Vector2 way = (line[i] - m_Edge.Middle).Normalized();
            float outer = line[i].DistanceTo(m_Edge.Middle), inner = Mathf.Min(outer, Radius(m_Hole, way));
            bool low = m_Standing && line[i].Y < m_Ground + 0.01f;
            float front = Face(-1, line[i]), back = Face(1, line[i]);
            for (int row = 0; row <= rows; row++)
            {
                float share = row / (float)rows;
                bool inside = row > 0 && row < rows;
                Vector3 rough = At(m_Edge.Middle + (way * inner), Mathf.Lerp(front, back, share));
                // More broke away where the blast left the wall.
                float funnel = m_Away > 0 ? share : 1 - share;
                float kept = Mathf.Clamp(Mathf.Min(funnel / 0.22f, (1 - funnel) / 0.42f), 0, 1);
                float hollow = (0.055f * Fracture.Ridges(rough * 5.5f)) + (0.035f * (0.5f + (0.5f * Fracture.Noise(rough * 14)))) + (0.012f * Fracture.Noise(rough * 37));
                float radius = Mathf.Lerp(outer, inner, Mathf.Pow(kept, 0.7f)) + (inside && !low ? Mathf.Max(hollow, 0) * Mathf.Min(1, kept + 0.35f) : 0);
                float depth = Mathf.Lerp(front, back, share + (inside ? Fracture.Noise((rough * 11) + new Vector3(40, 0, 0)) * 0.45f / rows : 0));
                Vector2 point = m_Edge.Middle + (way * radius);
                point.Y = low ? line[i].Y : m_Standing ? Mathf.Max(point.Y, m_Ground + Floor) : point.Y;
                places[i, row] = At(point, depth);
                // Hollows get less light.
                tones[i, row] = Grey(Mathf.Clamp(1.02f - (hollow * 3.6f) + (0.14f * Fracture.Noise(rough * 4)), 0.45f, 1), 0);
            }
        }

        for (int i = 0; i < line.Count; i++)
        {
            int next = (i + 1) % line.Count;
            Vector3 inwards = Way(m_Edge.Middle - ((line[i] + line[next]) / 2), 0);
            for (int row = 0; row < rows; row++)
            {
                AddSmooth(m_Materials.Broken, Corner(i, row, inwards), Corner(next, row, inwards), Corner(next, row + 1, inwards), tones[i, row], tones[next, row], tones[next, row + 1]);
                AddSmooth(m_Materials.Broken, Corner(i, row, inwards), Corner(next, row + 1, inwards), Corner(i, row + 1, inwards), tones[i, row], tones[next, row + 1], tones[i, row + 1]);
            }
        }

        // Pebbles that stayed in it
        for (int i = 0; i < line.Count; i++)
        {
            int row = m_Random.Next(1, rows);
            AddCrumb(places[i, row], 0.008f + (m_Random.NextSingle() * 0.016f), Grey(0.22f + (m_Random.NextSingle() * 0.3f), Loose(0.05f)));
        }

        (Vector3, Vector3) Corner(int i, int row, Vector3 inwards)
        {
            int count = line.Count;
            Vector3 around = places[(i + 1) % count, row] - places[(i + count - 1) % count, row], through = places[i, Math.Min(row + 1, rows)] - places[i, Math.Max(row - 1, 0)];
            Vector3 normal = around.Cross(through);
            return (places[i, row], normal.LengthSquared() < 1e-12f ? inwards.Normalized() : normal.Dot(inwards) < 0 ? -normal.Normalized() : normal.Normalized());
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

    /// <summary>One brick without the joints around it.</summary>
    private const float Joint = 0.011f, Brick = (Breach.HalfBrick * 2) - Joint, Course = Breach.CourseHeight - Joint;

    private void AddBricks()
    {
        Material bricks = m_Materials.Brick;
        // Plaster came off here. What is below lies a little deeper, with a visible edge all around.
        foreach (int side in new[] { -1, 1 })
        {
            Vector3 outwards = Way(Vector2.Zero, side);
            foreach ((Vector2 a, Vector2 b, Vector2 c) in Between(m_Hole, m_Edge))
            {
                AddTriangle(bricks, Deeper(a), Deeper(b), Deeper(c), outwards, BareBrick);
            }

            // Two layers of plaster: the painted one breaks first, the coarse one below it holds a little longer.
            for (int i = 0; i < m_Edge.Points.Length; i++)
            {
                Vector2 a = m_Edge.Points[i], b = m_Edge.Points[(i + 1) % m_Edge.Points.Length];
                Vector2 c = Coarse(a, side), d = Coarse(b, side);
                Vector3 inwards = Way(m_Edge.Middle - ((a + b) / 2), 0);
                Color light = (m_Mortar * (1.35f + Loose(0.2f))) with { A = 1 }, tone = (m_Mortar * (0.95f + Loose(0.25f))) with { A = 1 };
                AddQuad(m_Materials.Grain, At(a, Face(side, a)), At(b, Face(side, b)), Middle(b), Middle(a), inwards, light);
                AddQuad(m_Materials.Grain, Middle(a), Middle(b), Middle(d), Middle(c), outwards, tone);
                AddQuad(m_Materials.Grain, Middle(c), Middle(d), Deeper(d + ((m_Edge.Middle - d).Normalized() * 0.008f)), Deeper(c + ((m_Edge.Middle - c).Normalized() * 0.008f)), inwards, tone * 0.8f);
            }

            Vector3 Middle(Vector2 point) => At(point, Face(side, point) - (side * PlasterDepth * 0.4f));

            Vector2 Coarse(Vector2 point, int side)
            {
                Vector2 way = (point - m_Edge.Middle).Normalized();
                float outer = point.DistanceTo(m_Edge.Middle), room = Mathf.Max(0, outer - Radius(m_Hole, way) - 0.012f);
                float more = 0.012f + (0.075f * Mathf.Clamp(0.45f + Fracture.Noise(new Vector3(point.X * 6, point.Y * 6, side * 3)), 0, 1)) + (0.012f * Fracture.Noise(new Vector3(point.X * 30, point.Y * 30, side)));
                return ToFloor(m_Edge.Middle + (way * (outer - Mathf.Clamp(more, 0, room))));
            }

            Vector3 Deeper(Vector2 point) => At(point, Face(side, point) - (side * PlasterDepth));
        }

        // Mortar inside of the wall
        for (int i = 0; i < m_Hole.Points.Length; i++)
        {
            Vector2 a = m_Hole.Points[i], b = m_Hole.Points[(i + 1) % m_Hole.Points.Length];
            float front = Face(-1, a) + PlasterDepth, back = Face(1, a) - PlasterDepth;
            AddQuad(m_Materials.Grain, At(a, front), At(b, front), At(b, back), At(a, back), Way(m_Hole.Middle - ((a + b) / 2), 0), m_Mortar * 0.8f);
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
                    Lay(new Vector2(a.X + (side * ((Brick / 2) - over)), middle.Y), depth, new Vector3(Brick, Mathf.Abs(a.Y - b.Y) - Joint, deep), 0.05f);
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
                        Lay(new Vector2(x, middle.Y + (side * ((Course / 2) - (m_Random.NextSingle() * 0.022f)))), depth, new Vector3((Mathf.Abs(a.X - b.X) / count) - Joint, Course, deep), 0.07f);
                    }
                }
            }
        }

        void Lay(Vector2 point, float depth, Vector3 size, float turn)
        {
            Basis wall = new(Way(Vector2.Right, 0), Way(new Vector2(0, 1), 0), Way(Vector2.Zero, 1));
            AddBody(BrokenBrick(size, 0, m_Random.Next(1, 4)), At(point, depth), wall * Basis.FromEuler(new Vector3(Loose(turn), Loose(turn), Loose(turn))), 0.0035f, 0.12f, BrickLook(0.3f));
        }
    }

    private void AddTornSheet()
    {
        Vector2[] line = m_Edge.Points;
        // A thin dull cut, and between the two sheets the dusty filling of the wall. Bright metal here would be a shining outline.
        const float sheet = 0.003f;
        for (int i = 0; i < line.Length; i++)
        {
            Vector2 a = line[i], b = line[(i + 1) % line.Length];
            Vector3 inwards = Way(m_Edge.Middle - ((a + b) / 2), 0);
            foreach (int side in new[] { -1, 1 })
            {
                AddQuad(m_Solid, At(a, Face(side, a)), At(b, Face(side, b)), At(b, Face(side, b) - (side * sheet)), At(a, Face(side, a) - (side * sheet)), inwards, Grey(0.17f, 0));
            }

            AddQuad(m_Materials.Grain, At(a, Face(-1, a) + sheet), At(b, Face(-1, b) + sheet), At(b, Face(1, b) - sheet), At(a, Face(1, a) - sheet), inwards, new Color(0.2f, 0.17f, 0.14f));
        }

        // Petals between the tears, thrown to the side where the blast went.
        foreach (int side in new[] { -1, 1 })
        {
            for (int first = 0; first < line.Length; first += PetalPoints)
            {
                Petal(side, first);
            }
        }

        void Petal(int side, int first)
        {
            Vector2[] root = [.. Enumerable.Range(first, PetalPoints + 1).Select(i => line[i % line.Length])];
            Vector2 middle = (root[0] + root[^1]) / 2, across = root[^1] - root[0];
            if (m_Standing && (middle.Y < m_Ground + 0.12f || m_Random.NextSingle() < 0.1f))
            {
                return;
            }

            Vector2 way = (m_Edge.Middle - middle).Normalized();
            float length = Mathf.Min(across.Length() * (0.45f + (0.5f * m_Random.NextSingle())), m_Standing ? 0.6f : 0.2f);
            // The sheet in front has to pass through the wall, the other one can fold back completely.
            float bend = side == (int)m_Away ? 0.7f + (m_Random.NextSingle() * 1.1f) : 1.0f + (m_Random.NextSingle() * 0.4f);
            float tip = Loose(0.8f), blunt = 0.06f + (0.24f * m_Random.NextSingle()), taper = 0.8f + (m_Random.NextSingle() * 0.5f), twist = Loose(0.16f);
            var seed = new Vector3(m_Random.NextSingle(), m_Random.NextSingle(), m_Random.NextSingle()) * 70;
            // Stiff sheet metal only gives way at the wall and at one or two straight folds. Between them it stays as it was, with all its ribs.
            float first1 = 0.1f + (0.12f * m_Random.NextSingle()), second = 0.5f + (0.3f * m_Random.NextSingle());
            float[] angles = [bend * 0.45f, bend, bend * (m_Random.NextSingle() < 0.6f ? 1.4f : 0.75f)];
            // Fine enough for the ribs, whichever way they run through the petal.
            int columns = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(across.X) / 0.022f), 9, 30);
            // Only the last bit has teeth. If they began further down, the whole petal would have pleats like cloth.
            const float teethFrom = 0.86f;
            float[] shares = [.. Enumerable.Range(0, 3).SelectMany(part =>
            {
                float from = part == 0 ? 0 : part == 1 ? first1 : second, to = part == 0 ? first1 : part == 1 ? second : 1;
                int parts = Mathf.Clamp(Mathf.CeilToInt((to - from) * length * Mathf.Abs(way.X) / 0.022f), 1, 12);
                return Enumerable.Range(0, parts).Select(i => Mathf.Lerp(from, to, i / (float)parts));
            }).Where(share => share < teethFrom - 0.02f), teethFrom, 1];
            float level = Enumerable.Range(0, 5).Average(i => Face(side, root[i]));
            var places = new Vector3[columns + 1, shares.Length];
            // Torn, not cut: both sides have small sharp corners.
            float[] torn = [.. shares.Select(share => Mathf.Min(share * 5, 1) * Loose(0.1f))], torn2 = [.. shares.Select(share => Mathf.Min(share * 5, 1) * Loose(0.1f))];
            for (int column = 0; column <= columns; column++)
            {
                float at = column / (float)columns, place = at * PetalPoints;
                int left = Math.Min((int)place, PetalPoints - 1);
                Vector2 start = root[left].Lerp(root[left + 1], place - left);
                // The tip is torn into sharp teeth.
                float shorter = 1 - (0.3f * Mathf.Abs(Fracture.Noise(new Vector3(at * 6, 40, 0) + seed))) - (column % 2 == 0 ? 0 : 0.03f + (0.11f * m_Random.NextSingle()));
                for (int step = 0; step < shares.Length; step++)
                {
                    float share = shares[step];
                    float teeth = at < 0.5f ? torn[step] : torn2[step];
                    float narrow = Mathf.Max(0.02f, Mathf.Lerp(1, blunt, Mathf.Pow(share, taper)) + (teeth * (1 - (0.5f * share))));
                    // Where this bit was before the blast: the ribs of the wall run on through it.
                    float reach = length * (share <= teethFrom ? share : Mathf.Lerp(teethFrom, Mathf.Max(shorter, teethFrom - 0.12f), (share - teethFrom) / (1 - teethFrom)));
                    Vector2 flat = middle + ((start - middle) * narrow) + (across * tip * share * 0.5f);
                    float rib = share <= 0 ? Face(side, start) - level : Rib(flat + (way * reach));
                    // Along the folds, and the ribs stand upright on them.
                    (float along, float depth) = (0, 0);
                    float turned = angles[0];
                    for (int part = 0; part < 3; part++)
                    {
                        float from = part == 0 ? 0 : part == 1 ? first1 : second, to = part == 0 ? first1 : part == 1 ? second : 1;
                        float piece = Mathf.Clamp((reach / length) - from, 0, to - from) * length;
                        if (piece > 0)
                        {
                            turned = angles[part];
                            along += piece * Mathf.Cos(turned);
                            depth += piece * Mathf.Sin(turned);
                        }
                    }

                    turned *= Mathf.Min(share * 8, 1);
                    along -= rib * m_Away * Mathf.Sin(turned);
                    depth = (depth * m_Away) + (rib * Mathf.Cos(turned)) + (twist * share * (at - 0.5f) * narrow * across.Length());
                    places[column, step] = At(ToFloor(flat + (way * along)), level + depth);
                }
            }

            // The middle of a few places, so that a rib that crosses the grid at an angle has a straight edge.
            float Rib(Vector2 point) => Mathf.Clamp(Enumerable.Range(-1, 3).Average(i => Face(side, point + new Vector2(i * 0.006f, 0))) - level, -0.08f, 0.08f);

            int PartOf(float share) => share < first1 - 0.001f ? 0 : share < second - 0.001f ? 1 : 2;

            for (int step = 0; step < shares.Length - 1; step++)
            {
                float share = shares[step], next = shares[step + 1], turned = angles[PartOf(share)];
                // What was the outside of the wall keeps its paint and is burnt at the tip. The other face is bare.
                Vector3 painted = Way(-way * m_Away * Mathf.Sin(turned) * side, side * Mathf.Cos(turned));
                for (int column = 0; column < columns; column++)
                {
                    foreach (bool front in new[] { true, false })
                    {
                        (Vector3, Vector3) a = Corner(column, step), b = Corner(column + 1, step), c = Corner(column + 1, step + 1), d = Corner(column, step + 1);
                        Material material = front ? m_Skin?.Material ?? m_Steel : m_Bare;
                        Color low = front ? Burnt(share) : Bare(share), high = front ? Burnt(next) : Bare(next);
                        AddSmooth(material, a, b, c, low, low, high);
                        AddSmooth(material, a, c, d, low, high, high);

                        // Round along a rib, but with a hard edge at every fold: only rows of the same flat part count.
                        (Vector3, Vector3) Corner(int x, int y)
                        {
                            int above = y > step && y < shares.Length - 2 && PartOf(shares[y]) == PartOf(share) ? y + 1 : step + 1;
                            int below = y == step && y > 0 && PartOf(shares[y - 1]) == PartOf(share) ? y - 1 : step;
                            Vector3 normal = (places[Math.Min(x + 1, columns), y] - places[Math.Max(x - 1, 0), y]).Cross(places[x, above] - places[x, below]);
                            normal = normal.LengthSquared() < 1e-12f ? painted.Normalized() : normal.Normalized();
                            normal = normal.Dot(painted) < 0 ? -normal : normal;
                            return front ? (places[x, y] + (normal * 0.002f), normal) : (places[x, y], -normal);
                        }
                    }
                }
            }
        }

        Color Bare(float share) => Grey(0.3f + (0.14f * share), -0.006f);

        Color Burnt(float share) => ((m_Skin?.Tint ?? Colors.White) * (1 - (0.65f * share))) with { A = 1 };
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
            if (Mathf.Abs(a.X - b.X) > 0.002f)
            {
                // Along the grain a board only splits.
                continue;
            }

            // Long pointed fibres where a board is broken. The outside of them is still the board that everybody knows.
            float towards = Mathf.Sign(m_Hole.Middle.X - a.X), low = Mathf.Min(a.Y, b.Y), high = Mathf.Max(a.Y, b.Y);
            foreach (int side in new[] { -1, 1 })
            {
                // Every board has its own length, longest somewhere in its middle
                float reach = (m_Standing ? 0.26f : 0.1f) * (0.35f + (0.65f * m_Random.NextSingle())), peak = m_Random.NextSingle();
                float y = low;
                while (y < high - 0.002f)
                {
                    float thick = Mathf.Min(0.006f + (m_Random.NextSingle() * 0.02f), high - y);
                    float near = 1 - Mathf.Abs(((y - low) / (high - low)) - peak);
                    float longer = 0.012f + (reach * near * near * (0.35f + (0.65f * m_Random.NextSingle())));
                    float lean = m_Away * longer * m_Random.NextSingle() * 0.45f;
                    float face = Face(side, a), inner = face - (side * board);
                    var tip = new Vector2(a.X + (towards * longer), y + (thick * m_Random.NextSingle()) + (Loose(0.25f) * longer));
                    Vector3 point = At(ToFloor(tip), Mathf.Lerp(face, inner, 0.2f + (0.6f * m_Random.NextSingle())) + lean);
                    Vector3 frontLow = At(new Vector2(a.X, y), face), frontHigh = At(new Vector2(a.X, y + thick), face);
                    Vector3 backLow = At(new Vector2(a.X, y), inner), backHigh = At(new Vector2(a.X, y + thick), inner);
                    Color tone = Fresh();
                    AddTriangle(m_Skin?.Material ?? m_Solid, frontLow, frontHigh, point, Way(Vector2.Zero, side), m_Skin?.Tint ?? tone);
                    AddTriangle(m_Solid, backLow, backHigh, point, Way(Vector2.Zero, -side), tone * 0.8f);
                    AddTriangle(m_Solid, frontLow, backLow, point, Way(new Vector2(0, -1), 0), tone * 0.85f);
                    AddTriangle(m_Solid, frontHigh, backHigh, point, Way(new Vector2(0, 1), 0), tone);
                    y += thick;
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
        List<Vector2> line = Finer(m_Edge.Points, 0.1f);
        int corners = line.Count;
        const int rings = 6;
        float reach = m_Standing || m_Breach.IsCeiling ? 0.75f : 0.4f;
        foreach (int side in new[] { -1, 1 })
        {
            // The side of the explosion is blacker.
            float dark = side == (int)m_Away ? 0.36f : 0.72f;
            var places = new (Vector3 Place, float Alpha)?[corners, rings + 1];
            for (int i = 0; i < corners; i++)
            {
                // Exactly along the edge, with rays of different length like from a real blast
                Vector2 way = (line[i] - m_Edge.Middle).Normalized();
                var turn = new Vector3(way.X, way.Y, m_Breach.Variant + (side * 0.3f));
                float start = line[i].DistanceTo(m_Edge.Middle), far = reach * (0.75f + (0.45f * Fracture.Noise(turn * 2.2f)) + (0.3f * Fracture.Noise(turn * 9)));
                float ray = 0.85f + (0.3f * Fracture.Noise(turn * 14));
                for (int ring = 0; ring <= rings; ring++)
                {
                    float share = ring / (float)rings;
                    Vector2 point = ToFloor(m_Edge.Middle + (way * (start + 0.001f + (Mathf.Max(far, 0.12f) * share))));
                    float cloud = ray * (0.85f + (0.3f * Fracture.Noise(new Vector3(point.X, point.Y, 0) * 8)));
                    places[i, ring] = OnWall(side, point) is float depth ? (At(point, depth + (side * 0.0018f)), dark * cloud * Mathf.Pow(1 - share, 1.7f)) : null;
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

    /// <summary>The same line with more points on it.</summary>
    private static List<Vector2> Finer(Vector2[] points, float longest)
    {
        List<Vector2> result = [];
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 a = points[i], b = points[(i + 1) % points.Length];
            int parts = Mathf.Clamp(Mathf.CeilToInt(a.DistanceTo(b) / longest), 1, 60);
            result.AddRange(Enumerable.Range(0, parts).Select(part => a.Lerp(b, part / (float)parts)));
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
        // The grain that lies on every piece is a grey picture and takes away a third of the light.
        const float grain = 0.66f;
        Color[] tones = m_Materials.Tones.Value;
        return (tones[m_Random.Next(tones.Length)] * BareBrick * ((0.94f + Loose(0.12f)) / grain)) with { A = 1 };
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

        Add(material, (a, normal), (b, normal), (c, normal), first, second, third);
    }

    /// <summary>A triangle of a round surface: every corner has its own direction.</summary>
    private void AddSmooth(Material material, (Vector3 Place, Vector3 Normal) a, (Vector3 Place, Vector3 Normal) b, (Vector3 Place, Vector3 Normal) c, Color first, Color second, Color third)
    {
        if ((b.Place - a.Place).Cross(c.Place - a.Place).Dot(a.Normal + b.Normal + c.Normal) > 0)
        {
            (b, c, second, third) = (c, b, third, second);
        }

        Add(material, a, b, c, first, second, third);
    }

    private void Add(Material material, (Vector3 Place, Vector3 Normal) a, (Vector3 Place, Vector3 Normal) b, (Vector3 Place, Vector3 Normal) c, Color first, Color second, Color third)
    {
        if (!m_Target.TryGetValue(material, out var part))
        {
            m_Target[material] = part = ([], [], []);
        }

        part.Places.AddRange([a.Place, b.Place, c.Place]);
        part.Normals.AddRange([a.Normal, b.Normal, c.Normal]);
        part.Colors.AddRange([first, second, third]);
    }

    public static ArrayMesh ToMesh(IEnumerable<Part> parts)
    {
        var mesh = new ArrayMesh();
        foreach ((Material material, Vector3[] places, Vector3[] normals, Color[] colors) in parts)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = places;
            arrays[(int)Mesh.ArrayType.Normal] = normals;
            // The pictures of walls expect them as models have them, see ModAssets.WithSrgbCorners.
            bool simple = !WorldSurface.IsPossible && material is StandardMaterial3D { VertexColorIsSrgb: false };
            arrays[(int)Mesh.ArrayType.Color] = simple ? Array.ConvertAll(colors, color => color.LinearToSrgb()) : colors;
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
        }

        return mesh;
    }

    /// <summary>One piece alone, around its own middle.</summary>
    public static ArrayMesh ToMesh(Shape shape, Piece piece) => ToMesh(piece.Slices.Select(slice =>
    {
        Part part = shape.Loose.First(part => part.Material == slice.Material);
        System.Range range = slice.Start..(slice.Start + slice.Count);
        return new Part(slice.Material, [.. part.Places[range].Select(place => place - piece.Middle)], part.Normals[range], part.Colors[range]);
    }));

    /// <summary>One triangle of a millimeter for every material, so that the graphics card can prepare them early.</summary>
    public static ArrayMesh CreateSamples(Materials materials)
    {
        Vector3[] places = [Vector3.Zero, new(0, 0.001f, 0), new(0.001f, 0, 0)], normals = [Vector3.Back, Vector3.Back, Vector3.Back];
        Color[] colors = [Colors.White, Colors.White, Colors.White];
        return ToMesh(((Material[])[materials.Concrete, materials.Brick, materials.Broken, materials.Grain, materials.Crumbs, m_Solid, m_Steel, m_Bare, m_Stain]).Select(material => new Part(material, places, normals, colors)));
    }
}
