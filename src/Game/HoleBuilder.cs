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

    private static readonly ThreadShared m_Held = new();
    private static readonly StandardMaterial3D m_Solid = m_Held.Hold(new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.95f, CullMode = BaseMaterial3D.CullModeEnum.Disabled });
    private static readonly StandardMaterial3D m_Steel = m_Held.Hold(new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.42f, Metallic = 0.75f, CullMode = BaseMaterial3D.CullModeEnum.Disabled });
    private static readonly StandardMaterial3D m_Bare = m_Held.Hold(new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.5f, Metallic = 0.6f });
    private static readonly Material m_Stain = m_Held.Hold<Material>(WorldSurface.IsPossible ? PaintedSurface.CreateStain(null, srgbCorners: true) : new StandardMaterial3D
    {
        VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1, SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, RenderPriority = MarkLayer.PaintedOrder,
    });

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
        m_Standing = stage >= BreachStage.Open && !breach.IsCeiling;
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
        bool standing = stage >= BreachStage.Open && !breach.IsCeiling;
        float small = stage switch { BreachStage.Cracked => 0.55f, BreachStage.Open when breach.Largest > stage => 0.65f, _ => 1 };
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
            int corners = PetalPoints * (stage >= BreachStage.Open ? 10 : 7);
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
                // From a ceiling they come off as a band all around. Single ones look like rags that hang out of the hole.
                float loose = !concrete ? 0
                    : breach.IsCeiling ? small * (0.02f + (0.065f * flake) + (0.045f * Fracture.Ridges((place * 7) + seed)) + (0.02f * random.NextSingle()))
                    : small * (0.012f + (0.17f * flake * flake) + (0.05f * Fracture.Ridges((place * 9) + seed)) + (0.012f * random.NextSingle()));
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

        if (stage >= BreachStage.Open && stage < breach.Largest)
        {
            // The next larger hole is cut around this one, so this edge has to stay inside of that.
            WallLine next = EdgeOf(breach, stage + 1);
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 way = points[i] - hole.Middle;
                float most = Radius(next, way.Normalized()) * 0.995f;
                points[i] = points[i].Y > floor + 0.001f && way.Length() > most ? hole.Middle + (way.Normalized() * most) : points[i];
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
        // A thin dull cut, and between the two sheets the torn wool that keeps the cold out. Bright metal here would be a shining outline,
        // and one flat dark face looks like a missing texture.
        const float sheet = 0.003f;
        for (int i = 0; i < line.Length; i++)
        {
            Vector2 a = line[i], b = line[(i + 1) % line.Length];
            Vector3 inwards = Way(m_Edge.Middle - ((a + b) / 2), 0);
            foreach (int side in new[] { -1, 1 })
            {
                AddQuad(m_Solid, At(a, Face(side, a)), At(b, Face(side, b)), At(b, Face(side, b) - (side * sheet)), At(a, Face(side, a) - (side * sheet)), inwards, Grey(0.17f, 0));
            }

            Fill(a, b, inwards);
        }

        // Petals between the tears, thrown to the side where the blast went.
        foreach (int side in new[] { -1, 1 })
        {
            for (int first = 0; first < line.Length; first += PetalPoints)
            {
                Petal(side, first);
            }
        }

        void Fill(Vector2 a, Vector2 b, Vector3 inwards)
        {
            int along = Math.Max(1, Mathf.CeilToInt((b - a).Length() / 0.045f)), through = Math.Clamp(Mathf.CeilToInt(((Face(1, a) - Face(-1, a)) / 0.045f) + 0.5f), 2, 8);
            for (int i = 0; i < along; i++)
            {
                for (int k = 0; k < through; k++)
                {
                    Vector3 one = Wool(i, k), two = Wool(i + 1, k), three = Wool(i + 1, k + 1), four = Wool(i, k + 1);
                    AddQuad(m_Materials.Grain, one, two, three, four, inwards, Tone(one), Tone(two), Tone(three), Tone(four));
                }
            }

            // At the sheets it ends where they do, in between it is torn out deeper in some places. The same place gets the same depth from both sides.
            Vector3 Wool(int i, int k)
            {
                Vector2 point = a.Lerp(b, i / (float)along), away = (point - m_Edge.Middle).Normalized();
                float depth = Mathf.Lerp(Face(-1, point) + sheet, Face(1, point) - sheet, k / (float)through);
                bool ends = k == 0 || k == through || (m_Standing && point.Y < m_Ground + 0.05f);
                return At(point + (away * (ends ? 0 : 0.014f + (0.012f * Fracture.Noise(At(point, depth) * 5.5f)) + (0.004f * Fracture.Noise(At(point, depth) * 19)))), depth);
            }

            static Color Tone(Vector3 place) => (new Color(0.44f, 0.405f, 0.335f) * (0.8f + (0.35f * Fracture.Noise(place * 21)))) with { A = 1 };
        }

        void Petal(int side, int first)
        {
            Vector2[] root = [.. Enumerable.Range(first, PetalPoints + 1).Select(i => line[i % line.Length])];
            Vector2 middle = (root[0] + root[^1]) / 2, across = root[^1] - root[0];
            if (across.Length() < 0.05f || (m_Standing && (middle.Y < m_Ground + 0.12f || m_Random.NextSingle() < 0.15f)))
            {
                return;
            }

            // Everything is planned flat, as the sheet was before the blast: up is the way into the hole, right is along the tear.
            Vector2 right = across.Normalized(), up = right.Orthogonal();
            up = up.Dot(m_Edge.Middle - middle) < 0 ? -up : up;
            Vector2[] foot = [.. root.Select(point => new Vector2((point - middle).Dot(right), (point - middle).Dot(up)))];
            float wide = across.Length(), start = Mathf.Max(foot.Max(point => point.Y), 0) + 0.02f;
            float length = start + Mathf.Clamp(wide * (0.3f + (0.75f * m_Random.NextSingle())), 0.07f, m_Standing ? 0.55f : 0.2f);

            // Stiff metal gives way along a few straight lines and stays flat between them. The sheet in front has to pass through the wall.
            float bend = side == (int)m_Away ? 0.8f + (m_Random.NextSingle() * 1.3f) : 1.0f + (m_Random.NextSingle() * 0.4f);
            float curl = (m_Random.NextSingle() < 0.65f ? 1 : -0.7f) * (0.35f + (0.6f * m_Random.NextSingle())), late = Mathf.Lerp(start, length, 0.45f + (0.25f * m_Random.NextSingle()));
            (Vector2 Place, Vector2 Normal, float Angle)[] folds =
            [
                Fold(start, 0.12f, bend * 0.55f),
                Fold(start + ((length - start) * 0.16f), 0.12f, bend * 0.45f),
                Fold(late, Mathf.Min(0.9f, (late - start) / wide), curl),
            ];
            const float crushed = 0.03f;

            // The ribs of the wall run on through it. They are only lost where it is bent.
            float level = Median(root.Select(point => Face(side, point)));
            (bool sideways, List<Vector2> profile) = Ribs();

            List<Vector2[]> pieces = [];
            float tip = Loose(0.5f), blunt = 0.12f + (0.4f * m_Random.NextSingle());
            float[] rows = [start, .. Enumerable.Range(1, 3).Select(i => Mathf.Lerp(start, length, (i * 0.24f) + Loose(0.12f))), Mathf.Lerp(start, length, 0.9f)];
            (float Left, float Right)[] ends = [.. rows.Select((row, i) => Ends((row - start) / (length - start), i == 0 ? 0 : 0.13f))];
            for (int i = 0; i < PetalPoints; i++)
            {
                pieces.Add([foot[i], foot[i + 1], new Vector2(Mathf.Lerp(ends[0].Left, ends[0].Right, (i + 1f) / PetalPoints), start), new Vector2(Mathf.Lerp(ends[0].Left, ends[0].Right, i / (float)PetalPoints), start)]);
            }

            for (int i = 0; i + 1 < rows.Length; i++)
            {
                pieces.Add([new(ends[i].Left, rows[i]), new(ends[i].Right, rows[i]), new(ends[i + 1].Right, rows[i + 1]), new(ends[i + 1].Left, rows[i + 1])]);
            }

            // A few sharp corners of different size at the end
            for (float at = ends[^1].Left; at < ends[^1].Right - 0.004f;)
            {
                float next = at + 0.02f + (0.07f * m_Random.NextSingle());
                next = next > ends[^1].Right - 0.02f ? ends[^1].Right : next;
                pieces.Add([new(at, rows[^1]), new(next, rows[^1]), new(Mathf.Lerp(at, next, m_Random.NextSingle()), rows[^1] + ((next - at) * (0.25f + (0.9f * m_Random.NextSingle()))))]);
                at = next;
            }

            float hand = Mathf.Sign(Way(right, 0).Cross(Way(up, 0)).Dot(Way(Vector2.Zero, 1))) * side;
            foreach (Vector2[] piece in pieces)
            {
                List<List<Vector2>> cells = [[.. piece]];
                foreach ((Vector2 place, Vector2 normal, float _) in folds)
                {
                    foreach (float off in new[] { -crushed, 0, crushed })
                    {
                        cells = Cut(cells, point => (point - place).Dot(normal) - off);
                    }
                }

                foreach (Vector2 corner in profile.Skip(1).SkipLast(1))
                {
                    cells = Cut(cells, point => Along(point) - corner.X);
                }

                foreach (List<Vector2> cell in cells)
                {
                    for (int i = 1; i + 1 < cell.Count; i++)
                    {
                        float area = (cell[i] - cell[0]).Cross(cell[i + 1] - cell[0]);
                        Vector3 a = Bent(cell[0]), b = Bent(cell[i]), c = Bent(cell[i + 1]), normal = (b - a).Cross(c - a) * Mathf.Sign(area) * hand;
                        if (Mathf.Abs(area) < 1e-7f || normal.LengthSquared() < 1e-14f)
                        {
                            continue;
                        }

                        // What was the outside of the wall keeps its paint and is burnt at the tip. The other face is bare.
                        AddTriangle(m_Skin?.Material ?? m_Steel, a, b, c, normal, Painted(cell[0]), Painted(cell[i]), Painted(cell[i + 1]));
                        AddTriangle(m_Skin?.Material ?? m_Bare, a, b, c, -normal, Bare(cell[0]), Bare(cell[i]), Bare(cell[i + 1]));
                    }
                }
            }

            (Vector2, Vector2, float) Fold(float height, float askew, float angle) => (new Vector2(0, height), Vector2.Up.Rotated(Loose(askew)) * -1, angle);

            (float, float) Ends(float share, float torn)
            {
                float half = wide / 2 * Mathf.Lerp(1, blunt, Mathf.Pow(share, 1.2f)), shift = tip * share * wide * 0.5f;
                return (shift - (half * (1 + Loose(torn * 2))), shift + (half * (1 + Loose(torn * 2))));
            }

            Vector2 OnTheWall(Vector2 point) => middle + (right * point.X) + (up * point.Y);

            float Along(Vector2 point) => sideways ? OnTheWall(point).Y : OnTheWall(point).X;

            // Straight pieces of the outside of the wall, across its ribs: place and depth
            (bool, List<Vector2>) Ribs()
            {
                Vector2[] corners = [.. foot.Select(OnTheWall), OnTheWall(new(-wide / 2, length)), OnTheWall(new(wide / 2, length))];
                List<Vector2>[] both = [.. new[] { false, true }.Select(turned =>
                {
                    float low = corners.Min(point => turned ? point.Y : point.X) - 0.02f, high = corners.Max(point => turned ? point.Y : point.X) + 0.02f;
                    int count = Mathf.CeilToInt((high - low) / 0.006f);
                    return Enumerable.Range(0, count + 1).Select(i =>
                    {
                        float at = Mathf.Lerp(low, high, i / (float)count);
                        return new Vector2(at, Mathf.Clamp(Median(new[] { -0.13f, -0.04f, 0, 0.05f, 0.12f }.Select(off => Face(side, turned ? new Vector2(middle.X + off, at) : new Vector2(at, middle.Y + off)))) - level, -0.08f, 0.08f));
                    }).ToList();
                })];
                float[] height = [.. both.Select(points => points.Max(point => point.Y) - points.Min(point => point.Y))];
                bool rows = height[1] > height[0];
                return (rows, Mathf.Max(height[0], height[1]) < 0.006f ? [new(-100, 0), new(100, 0)] : Simpler(both[rows ? 1 : 0], 0.004f));
            }

            float Rib(Vector2 point)
            {
                float at = Along(point);
                int next = Math.Clamp(profile.FindIndex(corner => corner.X >= at), 1, profile.Count - 1);
                Vector2 a = profile[next - 1], b = profile[next];
                float height = Mathf.Lerp(a.Y, b.Y, Mathf.Clamp((at - a.X) / Mathf.Max(b.X - a.X, 1e-5f), 0, 1));
                return height * folds.Min(fold => Mathf.Clamp(Mathf.Abs((point - fold.Place).Dot(fold.Normal)) / crushed, 0, 1));
            }

            Vector3 Bent(Vector2 point)
            {
                Vector2 flat = point;
                float depth = Rib(point);
                for (int i = folds.Length - 1; i >= 0; i--)
                {
                    (Vector2 place, Vector2 normal, float angle) = folds[i];
                    if ((point - place).Dot(normal) > 0)
                    {
                        float far = (flat - place).Dot(normal), sin = Mathf.Sin(angle) * m_Away, cos = Mathf.Cos(angle);
                        flat += normal * ((far * cos) - (depth * sin) - far);
                        depth = (depth * cos) + (far * sin);
                    }
                }

                return At(ToFloor(OnTheWall(flat)), level + depth);
            }

            // Paint chips off where the sheet is bent, and soot sits on the torn end.
            float Worn(Vector2 point) => folds.Any(fold => Mathf.Abs((point - fold.Place).Dot(fold.Normal)) < 0.002f) ? 1 : 0;

            float Sooty(Vector2 point) => Mathf.Clamp((point.Y / length) + (0.35f * Fracture.Noise(At(OnTheWall(point), 0) * 9)), 0, 1);

            Color Painted(Vector2 point) => ((m_Skin?.Tint ?? Colors.White) * (1 - (0.25f * Sooty(point)))).Lerp(Grey(0.5f, 0), 0.4f * Worn(point)) with { A = 1 };

            // Bluish like zinc. In the warm light of the sun a neutral grey would look like cardboard.
            Color Bare(Vector2 point) => (new Color(0.34f, 0.395f, 0.46f) * (1 - (0.35f * Sooty(point)) + (0.25f * Worn(point)))) with { A = 1 };
        }

        static float Median(IEnumerable<float> values)
        {
            float[] sorted = [.. values.Order()];
            return sorted[sorted.Length / 2];
        }

        // Leaves out every point that lies almost on the line between others.
        static List<Vector2> Simpler(List<Vector2> points, float most)
        {
            (int far, float off) = (0, most);
            for (int i = 1; i < points.Count - 1; i++)
            {
                float height = Mathf.Abs(points[i].Y - Mathf.Lerp(points[0].Y, points[^1].Y, (points[i].X - points[0].X) / (points[^1].X - points[0].X)));
                (far, off) = height > off ? (i, height) : (far, off);
            }

            return far == 0 ? [points[0], points[^1]] : [.. Simpler(points[..(far + 1)], most).SkipLast(1), .. Simpler(points[far..], most)];
        }

        static List<List<Vector2>> Cut(List<List<Vector2>> cells, Func<Vector2, float> distance)
        {
            List<List<Vector2>> result = [];
            foreach (List<Vector2> cell in cells)
            {
                List<Vector2> front = [], back = [];
                for (int i = 0; i < cell.Count; i++)
                {
                    Vector2 a = cell[i], b = cell[(i + 1) % cell.Count];
                    float from = distance(a), to = distance(b);
                    if (from >= -1e-5f)
                    {
                        front.Add(a);
                    }

                    if (from <= 1e-5f)
                    {
                        back.Add(a);
                    }

                    if ((from > 1e-5f && to < -1e-5f) || (from < -1e-5f && to > 1e-5f))
                    {
                        Vector2 between = a.Lerp(b, from / (from - to));
                        front.Add(between);
                        back.Add(between);
                    }
                }

                result.AddRange(new[] { front, back }.Where(part => part.Count > 2));
            }

            return result;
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
            if (Mathf.Abs(a.X - b.X) > 0.002f)
            {
                // Along the grain a board only splits.
                continue;
            }

            float towards = Mathf.Sign(m_Hole.Middle.X - a.X), low = Mathf.Min(a.Y, b.Y), high = Mathf.Max(a.Y, b.Y);
            int boards = Math.Max(1, Mathf.RoundToInt((high - low) / (Breach.PlankWidth / 2)));
            foreach (int side in new[] { -1, 1 })
            {
                for (int k = 0; k < boards; k++)
                {
                    Board(side, a.X, towards, Mathf.Lerp(low, high, k / (float)boards), Mathf.Lerp(low, high, (k + 1f) / boards));
                }
            }
        }

        // No two boards break at the same place: some stick out into the hole, and all of them end in long pointed fibres.
        // The outside is still the board that everybody knows.
        void Board(int side, float x, float towards, float low, float high)
        {
            float more = m_Random.NextSingle(), stub = (m_Standing ? 0.17f : 0.2f) * more * more, sag = m_Away * stub * m_Random.NextSingle() * 0.4f;
            float face = Face(side, new Vector2(x, (low + high) / 2)), inner = face - (side * board), end = x + (towards * stub);
            (Material skin, Color paint) = (m_Skin?.Material ?? m_Solid, m_Skin?.Tint ?? Fresh());
            if (stub > 0.01f)
            {
                (low, high) = (low + 0.002f, high - 0.002f);
                Color inside = Fresh() * 0.8f, split = Fresh() * 0.9f;
                AddQuad(skin, In(x, low, face), In(x, high, face), In(end, high, face + sag), In(end, low, face + sag), Way(Vector2.Zero, side), paint);
                AddQuad(m_Solid, In(x, low, inner), In(x, high, inner), In(end, high, inner + sag), In(end, low, inner + sag), Way(Vector2.Zero, -side), inside);
                AddQuad(m_Solid, In(x, low, face), In(x, low, inner), In(end, low, inner + sag), In(end, low, face + sag), Way(new Vector2(0, -1), 0), split);
                AddQuad(m_Solid, In(x, high, face), In(x, high, inner), In(end, high, inner + sag), In(end, high, face + sag), Way(new Vector2(0, 1), 0), split);
            }

            (face, inner) = (face + sag, inner + sag);
            float reach = (m_Standing ? 0.2f : 0.13f) * (0.3f + (0.7f * m_Random.NextSingle())), peak = m_Random.NextSingle();
            for (float y = low; y < high - 0.002f;)
            {
                float thick = Mathf.Min(0.005f + (m_Random.NextSingle() * 0.014f), high - y);
                float near = 1 - Mathf.Abs(((y - low) / (high - low)) - peak);
                float longer = 0.012f + (reach * near * near * (0.25f + (0.75f * m_Random.NextSingle())));
                float lean = m_Away * longer * m_Random.NextSingle() * 0.45f;
                Vector3 point = In(end + (towards * longer), y + (thick * m_Random.NextSingle()) + (Loose(0.2f) * longer), Mathf.Lerp(face, inner, 0.2f + (0.6f * m_Random.NextSingle())) + lean);
                Vector3 frontLow = In(end, y, face), frontHigh = In(end, y + thick, face), backLow = In(end, y, inner), backHigh = In(end, y + thick, inner);
                Color tone = Fresh();
                AddTriangle(skin, frontLow, frontHigh, point, Way(Vector2.Zero, side), m_Skin?.Tint ?? tone);
                AddTriangle(m_Solid, backLow, backHigh, point, Way(Vector2.Zero, -side), tone * 0.8f);
                AddTriangle(m_Solid, frontLow, backLow, point, Way(new Vector2(0, -1), 0), tone * 0.85f);
                AddTriangle(m_Solid, frontHigh, backHigh, point, Way(new Vector2(0, 1), 0), tone);
                y += thick;
            }

            Vector3 In(float along, float height, float depth) => At(ToFloor(new Vector2(along, height)), depth);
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
        List<(Vector3[] Places, Color[] Tints)> surfaces = [];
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
            surfaces.Add((places, colors));
        }

        RayScene.Keep(mesh, surfaces);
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
