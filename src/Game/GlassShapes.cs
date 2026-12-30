using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using Flat = System.Numerics.Vector2;

namespace SubnetZero.Game;

/// <summary>Meshes of glass in all states. Everything is seen from the sheet: x to the right, y up, z out of the wall.</summary>
internal static class GlassShapes
{
    private const float Thickness = 0.006f;

    private static readonly Color m_Face = new(0.66f, 0.84f, 0.79f, 0.11f);
    private static readonly Color m_Edge = new(0.13f, 0.34f, 0.27f, 0.72f);
    private static readonly Color m_Crack = new(0.88f, 0.95f, 0.96f);

    /// <summary>One shard on its way, in the space of the map.</summary>
    /// <param name="Middle">Where it starts.</param>
    /// <param name="Points">Seen from its middle, in the plane of the sheet.</param>
    /// <param name="Wait">Seconds that it stays in its place before it falls.</param>
    /// <param name="Seconds">Until it lies on the ground.</param>
    internal readonly record struct Flight(Vector3 Middle, Flat[] Points, Vector3 Speed, float Wait, float Seconds, Vector3 Axis, float Angle);

    private sealed class Builder
    {
        public readonly List<Vector3> Points = [];
        public readonly List<Vector3> Normals = [];
        public readonly List<Color> Colors = [];
        public readonly List<float> First = [];
        public readonly List<float> Second = [];
        public readonly List<float> Third = [];

        public void AddTo(ArrayMesh mesh, Material material) => Finish()?.Invoke(mesh, material);

        /// <summary>Copies everything, so that the lists are free for the next sheet.</summary>
        public Action<ArrayMesh, Material>? Finish()
        {
            if (Points.Count == 0)
            {
                return null;
            }

            (Vector3[] points, Vector3[] normals, Color[] colors) = (Points.ToArray(), Normals.ToArray(), Colors.ToArray());
            float[][] more = [First.ToArray(), Second.ToArray(), Third.ToArray()];
            return (mesh, material) => Add(mesh, material, points, normals, colors, more);
        }

        public void Clear()
        {
            Points.Clear();
            Normals.Clear();
            Colors.Clear();
            First.Clear();
            Second.Clear();
            Third.Clear();
        }

        private static void Add(ArrayMesh mesh, Material material, Vector3[] points, Vector3[] normals, Color[] colors, float[][] more)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = points;
            arrays[(int)Mesh.ArrayType.Normal] = normals;
            arrays[(int)Mesh.ArrayType.Color] = colors;
            Mesh.ArrayFormat format = 0;
            for (int slot = 0; slot < more.Length; slot++)
            {
                if (more[slot].Length > 0)
                {
                    arrays[(int)Mesh.ArrayType.Custom0 + slot] = more[slot];
                    format |= (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << ((int)Mesh.ArrayFormat.FormatCustom0Shift + (slot * (int)Mesh.ArrayFormat.FormatCustomBits)));
                }
            }

            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: format);
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
        }

        public void Add(Vector3 point, Vector3 normal, Color color)
        {
            Points.Add(point);
            Normals.Add(normal);
            Colors.Add(color);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color color)
        {
            foreach (Vector3 point in (ReadOnlySpan<Vector3>)[a, c, b, a, d, c])
            {
                Add(point, normal, color);
            }
        }
    }

    /// <summary>Glass with cracks that is still in its frame. Every piece between the cracks reflects a little differently.</summary>
    /// <param name="glass">Of the whole sheet.</param>
    /// <param name="tint">Color of the corners of the whole sheet.</param>
    /// <param name="room">What one sees through it.</param>
    public static ArrayMesh Cracked(MapPane pane, IReadOnlyList<GlassFracture> hits, Material? glass, Color tint, (Vector4 Walls, Vector4 Look) room)
    {
        // White lines would be lost in front of the bright sky.
        Color crack = glass?.ResourceName == Core.PaneFinder.Daylight ? new Color(0.09f, 0.13f, 0.16f) : m_Crack;
        var mesh = new ArrayMesh();
        Builder sheet = new(), lines = new();
        var random = new Random(hits[0].Rays);
        foreach (Flat[] shard in hits[0].Shards())
        {
            Vector3 normal = new Vector3((random.NextSingle() - 0.5f) * 0.075f, (random.NextSingle() - 0.5f) * 0.075f, 1).Normalized();
            Color color = (tint * (0.93f + (random.NextSingle() * 0.16f))) with { A = tint.A };
            Fan(sheet, shard, 0, normal, color);
        }

        Fan(sheet, [.. hits[0].Hole], 0, Vector3.Back, tint);
        for (int i = 0; i < sheet.Points.Count; i++)
        {
            sheet.First.AddRange([room.Walls.X, room.Walls.Y, room.Walls.Z, room.Walls.W]);
            sheet.Second.AddRange([room.Look.X, room.Look.Y, room.Look.Z, room.Look.W]);
            sheet.Third.AddRange([pane.HalfSize.X, pane.HalfSize.Y, 0, 0]);
        }

        sheet.AddTo(mesh, GlassMaterials.SheetOf(glass?.ResourceName, true) ?? glass ?? GlassMaterials.Teeth);
        for (int i = 0; i < hits.Count; i++)
        {
            foreach ((Flat from, Flat to, float strength) in hits[i].Cracks())
            {
                Line(lines, from, to, 0.0009f + (0.0016f * strength), 0.0075f + (i * 0.0003f), crack with { A = 0.25f + (0.6f * strength) });
            }

            Crush(lines, hits[i], 0.0085f + (i * 0.0003f), random, crack);
        }

        lines.AddTo(mesh, GlassMaterials.Cracks);
        return mesh;
    }

    /// <summary>A dark hole and white powder around it.</summary>
    private static void Crush(Builder lines, GlassFracture hit, float depth, Random random, Color crack)
    {
        Flat[] hole = [.. hit.Hole];
        Flat middle = hit.Hit;
        for (int i = 0; i < hole.Length; i++)
        {
            Flat a = hole[i], b = hole[(i + 1) % hole.Length];
            float outside = 1.5f + (random.NextSingle() * 1.2f);
            Color white = crack with { A = 0.75f }, clear = crack with { A = 0 };
            Flat c = middle + ((b - middle) * outside), d = middle + ((a - middle) * outside), inner = middle + ((a - middle) * 0.45f), other = middle + ((b - middle) * 0.45f);
            Strip(inner, other, b, a, white, white);
            Strip(a, b, c, d, white, clear);
            foreach (Flat point in (ReadOnlySpan<Flat>)[middle, other, inner])
            {
                lines.Add(new Vector3(point.X, point.Y, depth), Vector3.Back, new Color(0.01f, 0.012f, 0.014f, 0.95f));
            }
        }

        void Strip(Flat a, Flat b, Flat c, Flat d, Color near, Color far)
        {
            foreach ((Flat point, Color color) in (ReadOnlySpan<(Flat, Color)>)[(a, near), (b, near), (c, far), (a, near), (c, far), (d, far)])
            {
                lines.Add(new Vector3(point.X, point.Y, depth), Vector3.Back, color);
            }
        }
    }

    /// <summary>The empty frame: teeth of glass at its edges and, for a window on a wall, the room behind it.</summary>
    /// <param name="room">Walls of the room, seen from the middle of the window, and what it looks like. Null for clear glass.</param>
    public static ArrayMesh Broken(MapPane pane, GlassFracture hit, (Vector4 Walls, Vector4 Look)? room)
    {
        var mesh = new ArrayMesh();
        if (room is (Vector4 walls, Vector4 look))
        {
            Builder back = new();
            (float x, float y) = (pane.HalfSize.X, pane.HalfSize.Y);
            back.Quad(new(-x, -y, 0), new(x, -y, 0), new(x, y, 0), new(-x, y, 0), Vector3.Back, Colors.White);
            for (int i = 0; i < 6; i++)
            {
                back.First.AddRange([walls.X, walls.Y, walls.Z, walls.W]);
                back.Second.AddRange([look.X, look.Y, look.Z, look.W]);
            }

            back.AddTo(mesh, GlassMaterials.Room);
        }

        Builder teeth = new();
        foreach (Flat[] tooth in hit.Teeth())
        {
            Prism(teeth, tooth, 0.008f, m_Face with { A = 0.14f }, m_Edge);
        }

        teeth.AddTo(mesh, GlassMaterials.Teeth);
        return mesh;
    }

    /// <summary>Many windows one after the other would leave a lot of memory to clean up.</summary>
    [ThreadStatic]
    private static Builder? m_Reused;

    /// <summary>All flying shards of one sheet, in the space of the map. Runs in any thread, the result makes a mesh of it in the main one.</summary>
    /// <param name="turn">From the sheet to the map.</param>
    public static Func<Material, ArrayMesh> Flying(IEnumerable<Flight> shards, Basis turn)
    {
        Builder all = m_Reused ??= new Builder();
        all.Clear();
        foreach (Flight shard in shards)
        {
            int before = all.Points.Count;
            Prism(all, shard.Points, -Thickness / 2, m_Face, m_Edge);
            for (int i = before; i < all.Points.Count; i++)
            {
                all.Points[i] = turn * all.Points[i];
                all.Normals[i] = turn * all.Normals[i];
                all.First.AddRange([shard.Middle.X, shard.Middle.Y, shard.Middle.Z, shard.Seconds]);
                all.Second.AddRange([shard.Speed.X, shard.Speed.Y, shard.Speed.Z, shard.Wait]);
                all.Third.AddRange([shard.Axis.X, shard.Axis.Y, shard.Axis.Z, shard.Angle]);
            }
        }

        Action<ArrayMesh, Material>? add = all.Finish();
        return material =>
        {
            var mesh = new ArrayMesh();
            add?.Invoke(mesh, material);
            return mesh;
        };
    }

    private static void Fan(Builder builder, Flat[] polygon, float depth, Vector3 normal, Color color)
    {
        for (int i = 1; i + 1 < polygon.Length; i++)
        {
            // The front of a triangle runs clockwise.
            foreach (Flat point in (ReadOnlySpan<Flat>)[polygon[0], polygon[i + 1], polygon[i]])
            {
                builder.Add(new Vector3(point.X, point.Y, depth), normal, color);
            }
        }
    }

    /// <summary>A piece of glass with two faces and the bright edges that broken glass has.</summary>
    private static void Prism(Builder builder, Flat[] polygon, float depth, Color face, Color edge)
    {
        Fan(builder, polygon, depth + Thickness, Vector3.Back, face);
        for (int i = 0; i < polygon.Length; i++)
        {
            Flat a = polygon[i], b = polygon[(i + 1) % polygon.Length];
            Vector3 normal = new Vector3(b.Y - a.Y, a.X - b.X, 0).Normalized();
            builder.Quad(new(a.X, a.Y, depth), new(b.X, b.Y, depth), new(b.X, b.Y, depth + Thickness), new(a.X, a.Y, depth + Thickness), normal, edge);
        }
    }

    private static void Line(Builder builder, Flat from, Flat to, float half, float depth, Color color)
    {
        Flat way = to - from;
        if (way.Length() < 1e-5f)
        {
            return;
        }

        Flat side = Flat.Normalize(new Flat(-way.Y, way.X)) * half;
        Flat a = from - side, b = to - side, c = to + side, d = from + side;
        builder.Quad(new(a.X, a.Y, depth), new(b.X, b.Y, depth), new(c.X, c.Y, depth), new(d.X, d.Y, depth), Vector3.Back, color);
    }
}
