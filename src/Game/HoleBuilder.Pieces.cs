using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Stones, bricks and everything else that lies on the ground after a wall broke.</summary>
internal sealed partial class HoleBuilder
{
    private static readonly Color m_Mortar = new(0.36f, 0.34f, 0.3f);

    /// <summary>Fine dust of the same bricks, a little paler.</summary>
    private Color BrickDust() => m_Materials.Tones.Value[0].Lerp(new Color(0.24f, 0.2f, 0.16f), 0.45f) * 1.4f;

    /// <summary>What light does to a brick where it is freshly broken: a purer red, only a little brighter.</summary>
    private static readonly Color m_FreshBrick = new(1.16f, 0.96f, 0.86f);

    /// <summary>The broken edge of plaster.</summary>
    public static readonly Color BarePlaster = new(0.32f, 0.3f, 0.265f);

    /// <summary>One piece that flies out of the wall and then stays where it fell.</summary>
    /// <param name="Middle">Where it lies in the end.</param>
    /// <param name="From">Where it was in the wall.</param>
    /// <param name="Delay">Seconds, because not everything comes down at once.</param>
    /// <param name="Slices">Its corners in <see cref="Shape.Loose"/>.</param>
    public sealed record Piece(Vector3 Middle, Vector3 From, float Delay, IReadOnlyList<(Material Material, int Start, int Count)> Slices);

    private readonly List<Piece> m_Pieces = [];

    /// <summary>Everything that <paramref name="build"/> adds belongs to one piece that can fly.</summary>
    private void AddPiece(Vector3 middle, Vector3 from, float delay, Action build)
    {
        Dictionary<Material, int> before = m_Loose.ToDictionary(part => part.Key, part => part.Value.Places.Count);
        var around = m_Target;
        m_Target = m_Loose;
        build();
        m_Target = around;
        m_Pieces.Add(new Piece(middle, from, delay, [.. m_Loose.Select(part => (part.Key, Start: before.GetValueOrDefault(part.Key), part.Value.Places.Count)).Where(slice => slice.Count > slice.Start).Select(slice => (slice.Key, slice.Start, slice.Count - slice.Start))]));
    }

    /// <param name="dust">0 to 1, how much of it lies on top.</param>
    private void AddBody(Fracture body, Vector3 middle, Basis turn, float roughness, float dust, Func<FractureSide, Vector3, (Material Material, Color Color)> look)
    {
        var seed = new Vector3(m_Random.NextSingle(), m_Random.NextSingle(), m_Random.NextSingle()) * 90;
        Dictionary<Vector3, (Material Material, Color Color)> looks = [];
        foreach ((Vector3 a, Vector3 b, Vector3 c, Vector3 normal, FractureSide side) in body.Triangles(roughness, seed))
        {
            if (!looks.TryGetValue(normal, out (Material Material, Color Color) found))
            {
                looks[normal] = found = look(side, normal);
            }

            Vector3 facing = turn * normal;
            float light = 1 + (roughness > 0 ? Loose(0.12f) : 0);
            Color color = (found.Color * light) with { A = 1 };
            if (dust > 0 && found.Material == m_Materials.Grain)
            {
                color = color.Lerp(m_Breach.Kind == BreachKind.Brick ? BrickDust() : new Color(0.42f, 0.36f, 0.3f), dust * Mathf.Clamp(facing.Y, 0, 1));
            }

            AddTriangle(found.Material, middle + (turn * a), middle + (turn * b), middle + (turn * c), facing, color);
        }
    }

    /// <summary>How high the middle has to be so that the lowest corner touches the ground.</summary>
    private static float Resting(Fracture body, Basis turn) => -body.Corners.Min(corner => (turn * corner).Y);

    /// <summary>A brick, most of the time with broken corners or only a part of one.</summary>
    /// <param name="broken">Chance that a part is missing.</param>
    private Fracture BrokenBrick(Vector3 size, float broken, int chips)
    {
        var body = new Fracture(size);
        if (m_Random.NextSingle() < broken)
        {
            float end = m_Random.NextSingle() < 0.5f ? -1 : 1;
            body.Cut(new Vector3(end, Loose(0.8f), Loose(1.1f)), size.X * (m_Random.NextSingle() * 0.42f));
            if (m_Random.NextSingle() < 0.5f)
            {
                body.Cut(new Vector3(end, Loose(2.4f), Loose(2.4f)), size.X * 0.2f);
            }
        }

        for (int i = 0; i < chips; i++)
        {
            Vector3 way = new Vector3(Sign(), Sign() * (0.5f + m_Random.NextSingle()), Sign() * (0.4f + m_Random.NextSingle())).Normalized();
            body.Cut(way, body.Corners.Max(way.Dot) - 0.006f - (m_Random.NextSingle() * 0.022f));
        }

        return body;

        float Sign() => m_Random.NextSingle() < 0.5f ? -1 : 1;
    }

    /// <summary>Colors of a brick: its own tone, redder where it broke, and mortar that still sticks to it.</summary>
    private Func<FractureSide, Vector3, (Material, Color)> BrickLook(float mortar)
    {
        Color tone = BrickTone();
        return (side, normal) => (m_Materials.Grain, side == FractureSide.Fresh ? (tone * m_FreshBrick) with { A = 1 }
            : m_Random.NextSingle() < mortar * (Mathf.Abs(normal.Y) > 0.9f ? 1 : 0.35f) ? tone.Lerp(m_Mortar * (0.8f + (m_Random.NextSingle() * 0.35f)), 0.35f + (m_Random.NextSingle() * 0.5f)) : tone);
    }

    /// <summary>A lump with sides in all directions. Large ones still have a piece of the painted wall.</summary>
    private Fracture Lump(float size, int cuts, bool skin)
    {
        var body = new Fracture(new Vector3(1.25f, 0.9f + Loose(0.3f), skin ? 0.6f + Loose(0.25f) : 0.85f + Loose(0.3f)) * size, skin ? 1 : 0);
        for (int i = 0; i < cuts; i++)
        {
            Vector3 way = new Vector3(Loose(2), Loose(2), skin ? Loose(0.9f) - 0.25f : Loose(2)).Normalized();
            if (way.LengthSquared() > 0.5f)
            {
                body.Cut(way, body.Corners.Max(way.Dot) * (0.62f + (m_Random.NextSingle() * 0.26f)));
            }
        }

        return body;
    }

    private Func<FractureSide, Vector3, (Material, Color)> StoneLook()
    {
        float light = 0.78f + (m_Random.NextSingle() * 0.22f);
        if (m_Breach.Kind != BreachKind.Concrete)
        {
            // Plaster and mortar
            Color tone = (m_Mortar * (0.85f + (light * 0.5f))) with { A = 1 };
            return (side, _) => side == FractureSide.Skin && m_Skin is not null ? (m_Skin.Material, m_Skin.Tint) : (m_Materials.Grain, tone);
        }

        return (side, _) => side == FractureSide.Skin && m_Skin is not null ? (m_Skin.Material, m_Skin.Tint) : (m_Materials.Broken, Grey(light * (0.9f + (m_Random.NextSingle() * 0.1f)), 0));
    }

    private void AddRubble()
    {
        bool stones = m_Breach.Kind is BreachKind.Concrete or BreachKind.Brick;
        bool open = m_Stage >= BreachStage.Open, heap = m_Standing && stones;
        if (stones)
        {
            AddDust();
        }

        if (heap)
        {
            AddHeap();
        }

        int count = open ? heap ? 150 : stones ? 80 : 52 : stones ? 18 : 11;
        float width = open ? m_Breach.HalfSize.X : 0.4f;
        for (int i = 0; i < count; i++)
        {
            // The largest ones first. They lie on the heap, the small ones roll further.
            float share = i / (float)count;
            float side = m_Random.NextSingle() < 0.68f ? m_Away : -m_Away;
            float far = Mathf.Pow(m_Random.NextSingle(), 1.9f - share) * (open ? 1.3f + share : 1.1f);
            float size = Mathf.Lerp(open ? m_Breach.Kind == BreachKind.Concrete ? 0.36f : 0.15f : 0.09f, 0.03f, Mathf.Pow(share, 0.42f)) * (0.8f + (m_Random.NextSingle() * 0.4f));
            var point = new Vector2(m_Hole.Middle.X + (width * (1 + (far * 0.35f)) * ((m_Random.NextSingle() + m_Random.NextSingle()) - 1)), m_Breach.IsCeiling ? Loose(2.2f) : 0.1f);
            if (RestAt(point, side * (far + (open ? 0 : m_Breach.HalfDepth + 0.05f)), heap) is not Vector3 rest)
            {
                continue;
            }

            var turn = new Basis(Vector3.Up, m_Random.NextSingle() * Mathf.Tau);
            Fracture? body = null;
            Func<FractureSide, Vector3, (Material, Color)>? look = null;
            switch (m_Breach.Kind)
            {
                case BreachKind.Brick when share < 0.62f:
                    // Most lie flat, some lean on others
                    turn *= new Basis(new Vector3(1, 0, Loose(1.5f)).Normalized(), Loose(heap && far < 0.8f ? 1.1f : 0.25f) + (m_Random.NextSingle() < 0.2f ? 1.57f : 0));
                    body = BrokenBrick(new Vector3(Brick, Course, 0.11f), 0.62f, m_Random.Next(1, 4));
                    look = BrickLook(0.45f);
                    break;
                case BreachKind.Concrete or BreachKind.Brick:
                    bool skin = size > 0.08f && m_Random.NextSingle() < 0.55f;
                    turn *= skin ? new Basis(Vector3.Right, (m_Random.NextSingle() < 0.7f ? -1.57f : 1.57f) + Loose(0.6f)) : Basis.FromEuler(new Vector3(Loose(6), 0, Loose(6)));
                    body = Lump(size, size > 0.1f ? 9 : 5, skin);
                    look = StoneLook();
                    break;
            }

            float height = Mathf.Lerp(m_Hole.Points.Min(corner => corner.Y), m_Hole.Points.Max(corner => corner.Y), 0.12f + (0.8f * m_Random.NextSingle()));
            Vector2 origin = new(Mathf.Clamp(point.X, m_Hole.Middle.X - (width * 0.8f), m_Hole.Middle.X + (width * 0.8f)), m_Breach.IsCeiling ? point.Y * 0.4f : height);
            Vector3 from = At(origin, side * m_Breach.HalfDepth * 0.6f);
            float delay = open ? Mathf.Pow(m_Random.NextSingle(), 3) * 0.35f : 0;
            Action build;
            if (body is not null)
            {
                rest.Y += Resting(body, turn) - (size * (heap ? 0.1f : 0.03f));
                build = () => AddBody(body, rest, turn, size > 0.05f ? 0.0045f + (size * 0.02f) : 0, 0.55f, look!);
            }
            else if (m_Breach.Kind == BreachKind.Sheet)
            {
                turn *= new Basis(Vector3.Right, Loose(0.35f));
                rest.Y += 0.025f;
                build = () => AddScrap(rest, turn, size * 1.5f);
            }
            else
            {
                // A piece of a board, broken across the grain at both ends
                var size3 = new Vector3(0.18f + (size * (2 + (m_Random.NextSingle() * 5))), 0.02f, i % 3 == 0 ? 0.1f + Loose(0.05f) : 0.02f + (m_Random.NextSingle() * 0.04f));
                var board = new Fracture(size3);
                foreach (int end in new[] { -1, 1, -1, 1 })
                {
                    board.Cut(new Vector3(end * 0.35f, Loose(0.5f), Loose(2)), size3.X * 0.35f * (0.38f + (m_Random.NextSingle() * 0.12f)));
                }

                turn *= Basis.FromEuler(new Vector3(Loose(0.25f), 0, Loose(0.14f)));
                rest.Y += Resting(board, turn);
                Color inside = Fresh(), outside = new Color(0.46f, 0.3f, 0.17f) * (0.75f + (m_Random.NextSingle() * 0.4f));
                build = () => AddBody(board, rest, turn, 0, 0, (side, normal) => (m_Solid, side == FractureSide.Old && normal.Y > 0.5f ? outside : side == FractureSide.Fresh ? inside : inside * 0.85f));
            }

            if (i < 64)
            {
                AddPiece(rest, from, delay, build);
            }
            else
            {
                build();
            }
        }

        for (int i = 0; stones && i < (open ? 420 : 50); i++)
        {
            float side = m_Random.NextSingle() < 0.6f ? m_Away : -m_Away;
            Vector2 point = new(m_Hole.Middle.X + (width * 1.6f * ((m_Random.NextSingle() + m_Random.NextSingle()) - 1)), m_Breach.IsCeiling ? Loose(2.6f) : 0.1f);
            if (RestAt(point, side * (Mathf.Pow(m_Random.NextSingle(), 1.4f) * 2.3f), heap) is Vector3 rest)
            {
                float size = 0.009f + (Mathf.Pow(m_Random.NextSingle(), 2.5f) * 0.032f);
                AddCrumb(rest + (Vector3.Up * size * 0.2f), size, m_Breach.Kind == BreachKind.Brick ? m_Random.NextSingle() < 0.6f ? (BrickTone() * 1.1f) with { A = 1 } : m_Mortar : Grey(0.3f + (m_Random.NextSingle() * 0.16f), 0.01f));
            }
        }
    }

    /// <summary>On the ground or on the heap, or null if there is nothing below.</summary>
    private Vector3? RestAt(Vector2 point, float depth, bool heap)
    {
        Vector3 above = At(point, m_Breach.IsCeiling ? -m_Breach.HalfDepth - 0.1f : depth);
        // Inside of the wall itself the map without holes knows no ground, but it is as high as beside it.
        bool within = !m_Breach.IsCeiling && Mathf.Abs(depth) < m_Breach.HalfDepth + 0.03f;
        float? ground = within ? At(new Vector2(0, m_Ground), 0).Y : GroundBelow(above);
        return ground is float low ? new Vector3(above.X, low + (heap ? HeapHeight(point.X, depth) : 0), above.Z) : null;
    }

    /// <summary>A pebble with six corners, because there are hundreds of them.</summary>
    private void AddCrumb(Vector3 middle, float size, Color color)
    {
        var turn = new Basis(Vector3.Up, m_Random.NextSingle() * Mathf.Tau);
        Vector3 Corner(float x, float y, float z) => middle + (turn * (new Vector3(x, y, z) * size * (0.7f + (m_Random.NextSingle() * 0.6f))));
        Vector3 top = Corner(0.1f, 0.55f, 0), low = middle - (Vector3.Up * size * 0.5f);
        Vector3[] ring = [Corner(0.8f, 0, 0.1f), Corner(0.1f, 0.05f, 0.6f), Corner(-0.8f, 0, 0), Corner(0, -0.05f, -0.6f)];
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = ring[i], b = ring[(i + 1) % 4], outwards = ((a + b) / 2) - middle;
            AddTriangle(m_Materials.Grain, a, b, top, outwards + (Vector3.Up * size * 0.3f), color);
            AddTriangle(m_Materials.Grain, a, b, low, outwards + (Vector3.Down * size * 0.3f), color);
        }
    }

    /// <summary>Low enough to walk through it, because it is only for the eyes.</summary>
    private float HeapHeight(float along, float depth)
    {
        float x = (along - m_Hole.Middle.X) / (m_Breach.HalfSize.X * 1.02f), y = (depth - (m_Away * 0.3f)) / 1.05f;
        var place = new Vector3(along * 2.6f, m_Breach.Variant * 7.1f, depth * 2.6f);
        // Flat and wide at its end, never a smooth hill
        float share = 1 - ((x * x) + (y * y)) + (0.3f * Fracture.Noise(place));
        return share <= 0 ? 0 : (0.2f * Mathf.Pow(Mathf.Min(share, 1.1f), 1.35f) * (0.85f + (0.3f * Fracture.Noise(place * 2.4f)))) + (0.022f * Mathf.Min(share * 4, 1) * Fracture.Noise(place * 8));
    }

    /// <summary>Dust and crumbs that carry the larger pieces.</summary>
    private void AddHeap()
    {
        const float step = 0.075f;
        float half = (m_Breach.HalfSize.X * 1.02f) + 0.25f, wide = 1.3f;
        int columns = Mathf.CeilToInt(half * 2 / step), rows = Mathf.CeilToInt(wide * 2 / step);
        float level = At(new Vector2(0, m_Ground), 0).Y;
        var places = new Vector3?[columns + 1, rows + 1];
        for (int column = 0; column <= columns; column++)
        {
            for (int row = 0; row <= rows; row++)
            {
                float along = m_Hole.Middle.X - half + (column * half * 2 / columns), depth = (m_Away * 0.3f) - wide + (row * wide * 2 / rows);
                // Nothing beside the hole inside of the wall
                bool within = Mathf.Abs(depth) < m_Breach.HalfDepth + 0.03f;
                float height = HeapHeight(along, depth);
                places[column, row] = RestAt(new Vector2(along, 0.1f), depth, false) is Vector3 low && Mathf.Abs(low.Y - level) < 0.3f && (!within || Mathf.Abs(along - m_Hole.Middle.X) < m_Breach.HalfSize.X + 0.05f)
                    ? low + (Vector3.Up * (height > 0.004f ? height : -0.02f)) : null;
            }
        }

        Material dust = m_Breach.Kind == BreachKind.Brick ? m_Materials.Crumbs : m_Materials.Broken;
        float bright = m_Breach.Kind == BreachKind.Brick ? 0.7f : 0.92f;
        for (int column = 0; column < columns; column++)
        {
            for (int row = 0; row < rows; row++)
            {
                if (places[column, row] is Vector3 a && places[column + 1, row] is Vector3 b && places[column + 1, row + 1] is Vector3 c && places[column, row + 1] is Vector3 d && Mathf.Max(Mathf.Max(a.Y, b.Y), Mathf.Max(c.Y, d.Y)) > level)
                {
                    AddSmooth(dust, (a, Normal(column, row)), (b, Normal(column + 1, row)), (c, Normal(column + 1, row + 1)), Tone(a), Tone(b), Tone(c));
                    AddSmooth(dust, (a, Normal(column, row)), (c, Normal(column + 1, row + 1)), (d, Normal(column, row + 1)), Tone(a), Tone(c), Tone(d));
                }
            }
        }

        Color Tone(Vector3 place) => Grey(bright * Mathf.Clamp(0.86f + (0.22f * Fracture.Noise(place * 3.1f)), 0.5f, 1), 0);

        Vector3 Normal(int column, int row)
        {
            Vector3 here = places[column, row]!.Value;
            Vector3 along = (places[Math.Min(column + 1, columns), row] ?? here) - (places[Math.Max(column - 1, 0), row] ?? here);
            Vector3 deep = (places[column, Math.Min(row + 1, rows)] ?? here) - (places[column, Math.Max(row - 1, 0)] ?? here);
            Vector3 normal = along.Cross(deep);
            return normal.LengthSquared() < 1e-12f ? Vector3.Up : normal.Y < 0 ? -normal.Normalized() : normal.Normalized();
        }
    }

    /// <summary>A thin layer of dust on the ground that ends in nothing.</summary>
    private void AddDust()
    {
        const int corners = 36, rings = 7;
        float reach = m_Stage >= BreachStage.Open ? 2.2f : 0.9f;
        float wide = m_Breach.IsCeiling ? 1 : (m_Breach.HalfSize.X + 1) / 2.2f;
        float middle = m_Standing || m_Breach.IsCeiling ? 0 : m_Away * (m_Breach.HalfDepth + 0.3f);
        var places = new (Vector3 Place, float Alpha)?[corners, rings + 1];
        for (int i = 0; i < corners; i++)
        {
            Vector2 way = Vector2.FromAngle(i * Mathf.Tau / corners);
            for (int ring = 0; ring <= rings; ring++)
            {
                float share = ring / (float)rings, far = reach * share;
                Vector2 off = new(way.X * far * wide, way.Y * far);
                Vector3? rest = m_Breach.IsCeiling ? RestAt(off, 0, false) : RestAt(new Vector2(m_Hole.Middle.X + off.X, 0.1f), middle + off.Y, false);
                if (rest is not Vector3 low)
                {
                    continue;
                }

                // The visible ground may be a little higher than the one that carries.
                System.Numerics.Vector3 above = new(low.X, low.Y + 0.12f, low.Z);
                float seen = m_Surfaces.Hit(above, -System.Numerics.Vector3.UnitY, 0.2f) is float distance ? above.Y - distance : low.Y;
                float cloud = 0.72f + (0.5f * Fracture.Noise(low * 1.7f)) + (0.3f * Fracture.Noise(low * 5.3f));
                places[i, ring] = (new Vector3(low.X, seen + 0.006f, low.Z), Mathf.Clamp(0.62f * Mathf.Pow(1 - share, 0.9f) * cloud, 0, 0.75f));
            }
        }

        Color tone = m_Breach.Kind == BreachKind.Brick ? new Color(0.5f, 0.43f, 0.37f) : new Color(0.52f, 0.5f, 0.47f);
        if (WorldSurface.IsPossible)
        {
            // Stains are measured against a wall of middle brightness, and dust is brighter.
            tone *= 1.4f;
        }

        for (int i = 0; i < corners; i++)
        {
            for (int ring = 0; ring < rings; ring++)
            {
                int next = (i + 1) % corners;
                if (places[i, ring] is { } a && places[next, ring] is { } b && places[next, ring + 1] is { } c && places[i, ring + 1] is { } d
                    && Mathf.Max(Mathf.Max(a.Place.Y, b.Place.Y), Mathf.Max(c.Place.Y, d.Place.Y)) - Mathf.Min(Mathf.Min(a.Place.Y, b.Place.Y), Mathf.Min(c.Place.Y, d.Place.Y)) < 0.15f)
                {
                    AddQuad(m_Stain, a.Place, b.Place, c.Place, d.Place, Vector3.Up, tone with { A = a.Alpha }, tone with { A = b.Alpha }, tone with { A = c.Alpha }, tone with { A = d.Alpha });
                }
            }
        }
    }

    /// <summary>Null inside of another wall too, or a scrap would stick in it far above the ground.</summary>
    private float? GroundBelow(Vector3 above) =>
        m_Map.FirstHit(new System.Numerics.Vector3(above.X, above.Y, above.Z), -System.Numerics.Vector3.UnitY, m_Breach.IsCeiling ? 8 : (above.Y - At(new Vector2(0, m_Ground), 0).Y) + 0.6f) is (float distance, _) && distance > 0.001f ? above.Y - distance : null;

    /// <summary>A torn bit of sheet metal with the ribs of the wall, a jagged edge and at most one straight fold. Some lie with the paint up.</summary>
    private void AddScrap(Vector3 middle, Basis turn, float size)
    {
        const float ribs = 0.24f, slope = 0.035f;
        float half = size * (0.8f + (m_Random.NextSingle() * 0.8f)), wide = size * (0.45f + (m_Random.NextSingle() * 0.3f));
        float fold = half * Loose(0.8f), steep = m_Random.NextSingle() < 0.55f ? 0.25f + (m_Random.NextSingle() * 0.7f) : 0.04f, lean = Loose(0.7f);
        float shift = m_Random.NextSingle() * ribs, high = 0.02f + (m_Random.NextSingle() * 0.025f), seed = m_Random.NextSingle() * 70;
        const int rows = 3;
        int columns = Mathf.Clamp(Mathf.CeilToInt(half * 2 / 0.02f), 6, 26);
        var places = new Vector3[columns + 1, rows + 1];
        for (int column = 0; column <= columns; column++)
        {
            float x = ((column * 2f / columns) - 1) * half;
            float narrow = Mathf.Sqrt(Mathf.Max(0.05f, 1 - Mathf.Pow(Mathf.Abs(x / half), 3)));
            float top = Tear(3), bottom = Tear(19), wave = Mathf.PosMod(x + shift, ribs);
            float rib = high * Mathf.Clamp(Mathf.Min(wave, 0.13f - wave) / slope, 0, 1);
            for (int row = 0; row <= rows; row++)
            {
                float z = Mathf.Lerp(-bottom, top, row / (float)rows);
                places[column, row] = middle + (turn * new Vector3(x, rib + (steep * Mathf.Max(0, x + (lean * z) - fold)), z));
            }

            // Sharp teeth on a long uneven line
            float Tear(float line) => wide * narrow * (0.75f + (0.6f * Fracture.Noise(new Vector3(x / size * 2.2f, line, seed))) + (column % 2 == 0 ? 0 : 0.05f + (m_Random.NextSingle() * 0.16f)));
        }

        bool painted = m_Skin is not null && m_Random.NextSingle() < 0.6f;
        Color tone = painted ? (m_Skin!.Tint * (0.45f + (m_Random.NextSingle() * 0.3f))) with { A = 1 } : Grey(0.2f + (m_Random.NextSingle() * 0.12f), -0.006f);
        Color below = Grey(0.17f, -0.006f);
        for (int column = 0; column < columns; column++)
        {
            for (int row = 0; row < rows; row++)
            {
                Both(places[column, row], places[column + 1, row], places[column + 1, row + 1]);
                Both(places[column, row], places[column + 1, row + 1], places[column, row + 1]);
            }
        }

        void Both(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 normal = (b - a).Cross(c - a).Normalized();
            normal = normal.Dot(turn.Y) < 0 ? -normal : normal;
            Vector3 up = normal * 0.001f;
            AddTriangle(painted ? m_Skin!.Material : m_Bare, a + up, b + up, c + up, normal, tone);
            AddTriangle(m_Bare, a - up, b - up, c - up, -normal, below);
        }
    }
}
