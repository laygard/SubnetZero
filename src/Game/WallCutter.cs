using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>A closed line on a wall that every ray from its middle meets once, counterclockwise.</summary>
public sealed record WallLine(Vector2 Middle, Vector2[] Points);

/// <summary>
/// Cuts pieces out of the model of a map, so that they can disappear. Works with every model, also of maps from mods:
/// what is inside of the line on both sides of the wall goes, everything else stays exactly as it was.
/// </summary>
public static class WallCutter
{
    private const float Tiny = 1e-5f;

    /// <summary>Paint, plinths and pipes on the wall fall together with it.</summary>
    public const float Margin = 0.09f;

    /// <summary>Beams that carry a ceiling hang further down. Nobody could fall past them.</summary>
    private const float BeamMargin = 0.16f;

    private static float DepthOf(Breach breach) => breach.HalfDepth + (breach.IsCeiling ? BeamMargin : Margin);

    /// <summary>One corner of a triangle, in the space of the map.</summary>
    internal readonly record struct Corner(Vector3 Place, Vector3 Normal, Vector4 Tangent, Color Color, Vector2 Uv)
    {
        public static Corner Between(in Corner a, in Corner b, float share) => new(
            a.Place.Lerp(b.Place, share), a.Normal.Lerp(b.Normal, share).Normalized(), a.Tangent.Lerp(b.Tangent, share), a.Color.Lerp(b.Color, share), a.Uv.Lerp(b.Uv, share));
    }

    /// <summary>What was cut out of one surface.</summary>
    internal sealed record Piece(Breach Breach, int Ring, Material? Material, List<Corner> Triangles);

    /// <summary>What most of a wall is painted with.</summary>
    /// <param name="Name">Name of the material.</param>
    /// <param name="Tint">Middle of the colors at the corners.</param>
    public sealed record Skin(string Name, Color Tint);

    /// <summary>Everything that was cut out of a model. The numbers are those of the walls of the map.</summary>
    /// <param name="Rings">For every wall what falls first and what falls then. Narrow walls have fewer of them. They belong to the model.</param>
    public sealed record Parts(MeshInstance3D?[,] Rings, Skin?[] Skins)
    {
        public static Parts None { get; } = new(new MeshInstance3D?[0, 0], []);
    }

    /// <summary>The lines to cut along for every breakable wall, from the smallest to the largest. Ring 0 is inside of the first one.</summary>
    internal static List<(Breach Breach, WallLine[] Lines, Godot.Aabb Bounds)> LinesOf(GameMap map) =>
        [.. map.Breaches.Select(breach => (breach, (WallLine[])[.. Enumerable.Range(1, (int)breach.Largest).Select(stage => HoleBuilder.EdgeOf(breach, (BreachStage)stage))])).Select(entry => (entry.breach, entry.Item2, BoundsOf(entry.breach, entry.Item2)))];

    /// <summary>
    /// The same lines, but down into the ground. The foot of a wall is cut along them, otherwise a few millimeters of it would
    /// stay in the way and throw a shadow. The ground itself is cut along the other ones and stays whole.
    /// </summary>
    private static WallLine[] IntoGround(Breach breach, WallLine[] lines)
    {
        const float deeper = 0.05f;
        float ground = -breach.HalfSize.Y + HoleBuilder.Floor + 0.001f;
        return breach.IsCeiling ? lines : [.. lines.Select(line => line with { Points = Array.ConvertAll(line.Points, point => point.Y < ground ? point + new Vector2(0, -deeper) : point) })];
    }

    private static bool IsUpright(List<Corner> polygon)
    {
        Vector3 normal = (polygon[1].Place - polygon[0].Place).Cross(polygon[2].Place - polygon[0].Place);
        return Mathf.Abs(normal.Y) < 0.5f * normal.Length();
    }

    /// <summary>Puts what was cut out back into the model, as parts of its own.</summary>
    /// <param name="isPaint">Whether a material belongs to walls. Signs and dirt do not.</param>
    internal static Parts AddRings(Node3D model, GameMap map, List<Piece> pieces, Func<string, bool> isPaint)
    {
        int count = map.Breaches.Count;
        var result = new Parts(new MeshInstance3D[count, (int)BreachStage.Full], new Skin?[count]);
        for (int i = 0; i < count; i++)
        {
            List<Piece> own = pieces.FindAll(piece => piece.Breach == map.Breaches[i]);
            for (int ring = 0; ring < (int)map.Breaches[i].Largest; ring++)
            {
                result.Rings[i, ring] = new MeshInstance3D { Mesh = Join(own.Where(piece => piece.Ring == ring)), Transform = model.Transform.AffineInverse() };
                model.AddChild(result.Rings[i, ring]);
            }

            result.Skins[i] = own.Where(piece => isPaint(piece.Material?.ResourceName ?? "")).GroupBy(piece => piece.Material!.ResourceName)
                .Select(group => (group.Key, Paint: PaintOf(group))).OrderByDescending(entry => entry.Paint.Area).Select(entry => new Skin(entry.Key, entry.Paint.Tint)).FirstOrDefault();
        }

        return result;
    }

    private static (float Area, Color Tint) PaintOf(IEnumerable<Piece> pieces)
    {
        float area = 0;
        Color sum = new(0, 0, 0, 0);
        foreach (List<Corner> corners in pieces.Select(piece => piece.Triangles))
        {
            for (int i = 0; i + 2 < corners.Count; i += 3)
            {
                float size = (corners[i + 1].Place - corners[i].Place).Cross(corners[i + 2].Place - corners[i].Place).Length() / 2;
                area += size;
                sum += (corners[i].Color + corners[i + 1].Color + corners[i + 2].Color) * (size / 3);
            }
        }

        return (area, area > 0 ? (sum / area) with { A = 1 } : Colors.White);
    }

    private static Godot.Aabb BoundsOf(Breach breach, WallLine[] lines)
    {
        float depth = DepthOf(breach);
        var result = new Godot.Aabb(ToMap(breach, lines[^1].Points[0], -depth), Vector3.Zero);
        foreach (Vector2 point in lines[^1].Points)
        {
            result = result.Expand(ToMap(breach, point, -depth)).Expand(ToMap(breach, point, depth));
        }

        return result;
    }

    public static Vector3 ToMap(Breach breach, Vector2 point, float depth) => WorldView.ToGodot(breach.ToMap(new System.Numerics.Vector2(point.X, point.Y), depth));

    private static (Vector2 Point, float Depth) FromMap(Breach breach, Vector3 place)
    {
        (System.Numerics.Vector2 point, float depth) = breach.FromMap(new System.Numerics.Vector3(place.X, place.Y, place.Z));
        return (new Vector2(point.X, point.Y), depth);
    }

    /// <summary>A copy of a shape without the parts that can break, or null if there are none. Does not touch the shape and may run in the background.</summary>
    /// <param name="place">Where the shape is on the map.</param>
    internal static ImporterMesh? Cut(ImporterMesh shape, Transform3D place, List<(Breach Breach, WallLine[] Lines, Godot.Aabb Bounds)> lines, List<Piece> pieces)
    {
        var result = new ImporterMesh { ResourceName = shape.ResourceName };
        bool changed = false;
        for (int surface = 0; surface < shape.GetSurfaceCount(); surface++)
        {
            // A copy, because the shape hands out its own list.
            Godot.Collections.Array arrays = shape.GetSurfaceArrays(surface).Duplicate();
            Mesh.PrimitiveType kind = shape.GetSurfacePrimitiveType(surface);
            changed |= kind == Mesh.PrimitiveType.Triangles && arrays.Count > 0 && CutSurface(arrays, place, lines, shape.GetSurfaceMaterial(surface), pieces);
            result.AddSurface(kind, arrays, null, null, shape.GetSurfaceMaterial(surface), shape.GetSurfaceName(surface), shape.GetSurfaceFormat(surface));
        }

        return changed ? result : null;
    }

    /// <summary>Returns true if something was cut out. Then the arrays only have the rest.</summary>
    private static bool CutSurface(Godot.Collections.Array arrays, Transform3D place, List<(Breach Breach, WallLine[] Lines, Godot.Aabb Bounds)> near, Material? material, List<Piece> pieces)
    {
        Vector3[] points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        Vector3[] normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        float[] tangents = arrays[(int)Mesh.ArrayType.Tangent].AsFloat32Array();
        Color[] colors = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
        Vector2[] uvs = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        Variant list = arrays[(int)Mesh.ArrayType.Index];
        int[] order = list.VariantType == Variant.Type.PackedInt32Array ? list.AsInt32Array() : [.. Enumerable.Range(0, points.Length)];
        Vector3[] placed = Array.ConvertAll(points, point => place * point);
        WallLine[][] deep = [.. near.Select(entry => IntoGround(entry.Breach, entry.Lines))];
        (Vector3 Start, Vector3 End)[] bounds = [.. near.Select(entry => (entry.Bounds.Position, entry.Bounds.End))];
        List<int> kept = new(order.Length);
        List<Corner> added = [];
        for (int i = 0; i + 2 < order.Length; i += 3)
        {
            Vector3 a = placed[order[i]], b = placed[order[i + 1]], c = placed[order[i + 2]];
            Vector3 low = a.Min(b).Min(c), high = a.Max(b).Max(c);
            int hit = FirstHit(low, high);
            if (hit < 0)
            {
                kept.Add(order[i]);
                kept.Add(order[i + 1]);
                kept.Add(order[i + 2]);
                continue;
            }

            List<List<Corner>> open = [[CornerAt(order[i]), CornerAt(order[i + 1]), CornerAt(order[i + 2])]];
            bool touched = false;
            for (; hit >= 0 && hit < near.Count; hit++)
            {
                (Breach breach, WallLine[] lines, Godot.Aabb box) = near[hit];
                if (!Overlap(box, low, high))
                {
                    continue;
                }

                List<List<Corner>> outside = [];
                foreach (List<Corner> polygon in open)
                {
                    touched |= Split(breach, IsUpright(polygon) ? deep[hit] : lines, polygon, outside, (ring, inside) => Collect(breach, ring, inside));
                }

                open = outside;
            }

            if (!touched)
            {
                kept.Add(order[i]);
                kept.Add(order[i + 1]);
                kept.Add(order[i + 2]);
                continue;
            }

            open.ForEach(polygon => AddFan(polygon, added));
        }

        if (kept.Count == order.Length)
        {
            return false;
        }

        if (kept.Count + added.Count == 0)
        {
            // Every surface keeps its number, so an empty one gets a triangle that nobody can see.
            kept.AddRange([order[0], order[0], order[0]]);
        }

        // The old corners stay, new ones follow behind them. Nobody counts the few that are not used any more.
        Transform3D back = place.AffineInverse();
        Basis turnBack = place.Basis.Inverse().Orthonormalized();
        kept.AddRange(Enumerable.Range(points.Length, added.Count));
        arrays[(int)Mesh.ArrayType.Vertex] = (Vector3[])[.. points, .. added.Select(corner => back * corner.Place)];
        arrays[(int)Mesh.ArrayType.Normal] = normals.Length == 0 ? default(Variant) : (Vector3[])[.. normals, .. added.Select(corner => turnBack * corner.Normal)];
        arrays[(int)Mesh.ArrayType.Tangent] = tangents.Length == 0 ? default(Variant) : (float[])[.. tangents, .. added.SelectMany(corner => TangentOf(corner, turnBack))];
        arrays[(int)Mesh.ArrayType.Color] = colors.Length == 0 ? default(Variant) : (Color[])[.. colors, .. added.Select(corner => corner.Color)];
        arrays[(int)Mesh.ArrayType.TexUV] = uvs.Length == 0 ? default(Variant) : (Vector2[])[.. uvs, .. added.Select(corner => corner.Uv)];
        arrays[(int)Mesh.ArrayType.Index] = kept.ToArray();
        for (int other = (int)Mesh.ArrayType.TexUV2; other < (int)Mesh.ArrayType.Index; other++)
        {
            arrays[other] = default(Variant);
        }

        return true;

        int FirstHit(Vector3 low, Vector3 high)
        {
            for (int k = 0; k < bounds.Length; k++)
            {
                (Vector3 start, Vector3 end) = bounds[k];
                if (low.X < end.X && high.X > start.X && low.Z < end.Z && high.Z > start.Z && low.Y < end.Y && high.Y > start.Y)
                {
                    return k;
                }
            }

            return -1;
        }

        Corner CornerAt(int index) => new(
            placed[index],
            normals.Length == 0 ? Vector3.Up : (place.Basis * normals[index]).Normalized(),
            tangents.Length == 0 ? Vector4.Zero : Turned(place.Basis * new Vector3(tangents[index * 4], tangents[(index * 4) + 1], tangents[(index * 4) + 2]), tangents[(index * 4) + 3]),
            colors.Length == 0 ? Colors.White : colors[index],
            uvs.Length == 0 ? Vector2.Zero : uvs[index]);

        void Collect(Breach breach, int ring, List<Corner> polygon)
        {
            Piece? piece = pieces.Find(entry => entry.Breach == breach && entry.Ring == ring && entry.Material == material);
            if (piece is null)
            {
                pieces.Add(piece = new Piece(breach, ring, material, []));
            }

            AddFan(polygon, piece.Triangles);
        }
    }

    private static Vector4 Turned(Vector3 way, float sign) => new(way.X, way.Y, way.Z, sign);

    private static float[] TangentOf(Corner corner, Basis turn)
    {
        Vector3 way = turn * new Vector3(corner.Tangent.X, corner.Tangent.Y, corner.Tangent.Z);
        return [way.X, way.Y, way.Z, corner.Tangent.W < 0 ? -1 : 1];
    }

    private static bool Overlap(Godot.Aabb bounds, Vector3 low, Vector3 high)
    {
        Vector3 start = bounds.Position, end = bounds.End;
        return low.X < end.X && high.X > start.X && low.Y < end.Y && high.Y > start.Y && low.Z < end.Z && high.Z > start.Z;
    }

    private static void AddFan(List<Corner> polygon, List<Corner> triangles)
    {
        for (int i = 1; i + 1 < polygon.Count; i++)
        {
            if ((polygon[i].Place - polygon[0].Place).Cross(polygon[i + 1].Place - polygon[0].Place).LengthSquared() > 1e-14f)
            {
                triangles.AddRange([polygon[0], polygon[i], polygon[i + 1]]);
            }
        }
    }

    /// <summary>Divides a polygon into what is outside of the hole and the rings inside of it. Returns false if nothing is inside.</summary>
    private static bool Split(Breach breach, WallLine[] lines, List<Corner> polygon, List<List<Corner>> outside, Action<int, List<Corner>> inside)
    {
        float depth = DepthOf(breach);
        List<List<Corner>> rest = [];
        List<Corner> between = polygon;
        foreach (float side in new[] { -1f, 1f })
        {
            (List<Corner> keep, List<Corner> beyond) = Divide(between, corner => depth - (side * FromMap(breach, corner.Place).Depth));
            between = keep;
            if (beyond.Count > 2)
            {
                rest.Add(beyond);
            }
        }

        if (between.Count < 3)
        {
            outside.Add(polygon);
            return false;
        }

        bool found = false;
        List<List<Corner>> open = [between];
        // From the largest line to the smallest: what is inside of one is looked at by the next.
        for (int line = lines.Length - 1; line >= 0; line--)
        {
            List<List<Corner>> within = [];
            foreach (List<Corner> part in open)
            {
                List<List<Corner>> without = [];
                if (!SplitAt(breach, lines[line], part, without, within))
                {
                    without = [part];
                }

                if (line == lines.Length - 1)
                {
                    rest.AddRange(without);
                }
                else
                {
                    without.ForEach(entry => inside(line + 1, entry));
                }
            }

            open = within;
            found |= within.Count > 0;
            if (!found)
            {
                outside.Add(polygon);
                return false;
            }
        }

        open.ForEach(entry => inside(0, entry));
        outside.AddRange(rest);
        return true;
    }

    private static bool SplitAt(Breach breach, WallLine line, List<Corner> polygon, List<List<Corner>> outside, List<List<Corner>> inside)
    {
        Vector2[] flat = new Vector2[polygon.Count];
        Vector2 low = new(float.MaxValue, float.MaxValue), high = new(float.MinValue, float.MinValue);
        for (int i = 0; i < flat.Length; i++)
        {
            flat[i] = FromMap(breach, polygon[i].Place).Point;
            (low, high) = (low.Min(flat[i]), high.Max(flat[i]));
        }

        // Most triangles are small and lie completely on one side of the line. They stay as they are.
        if (!Touches(line, low, high))
        {
            if (!Contains(line, flat[0]))
            {
                return false;
            }

            inside.Add(polygon);
            return true;
        }

        bool any = false;
        for (int i = 0; i < line.Points.Length; i++)
        {
            Vector2 from = line.Points[i], to = line.Points[(i + 1) % line.Points.Length];
            Vector2 first = (from - line.Middle).Normalized(), second = (to - line.Middle).Normalized(), edge = (to - from).Normalized();
            if (first.Cross(second) < 1e-7f)
            {
                continue;
            }

            if (IsBeside(flat, line.Middle, first, 1) || IsBeside(flat, line.Middle, second, -1))
            {
                continue;
            }

            (List<Corner> sector, _) = Divide(polygon, corner => first.Cross(FromMap(breach, corner.Place).Point - line.Middle));
            (sector, _) = Divide(sector, corner => -second.Cross(FromMap(breach, corner.Place).Point - line.Middle));
            if (sector.Count < 3)
            {
                continue;
            }

            (List<Corner> within, List<Corner> beyond) = Divide(sector, corner => edge.Cross(FromMap(breach, corner.Place).Point - from));
            if (within.Count > 2)
            {
                any = true;
                inside.Add(within);
            }

            if (beyond.Count > 2)
            {
                outside.Add(beyond);
            }
        }

        return any;
    }

    /// <summary>Whether a part of the line may be in this rectangle.</summary>
    private static bool Touches(WallLine line, Vector2 low, Vector2 high)
    {
        for (int i = 0; i < line.Points.Length; i++)
        {
            Vector2 a = line.Points[i], b = line.Points[(i + 1) % line.Points.Length];
            if (MathF.Min(a.X, b.X) <= high.X && MathF.Max(a.X, b.X) >= low.X && MathF.Min(a.Y, b.Y) <= high.Y && MathF.Max(a.Y, b.Y) >= low.Y)
            {
                return true;
            }
        }

        return false;
    }

    private static bool Contains(WallLine line, Vector2 point)
    {
        bool result = false;
        for (int i = 0; i < line.Points.Length; i++)
        {
            Vector2 a = line.Points[i], b = line.Points[(i + 1) % line.Points.Length];
            if (a.Y > point.Y != b.Y > point.Y && point.X < a.X + ((b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y)))
            {
                result = !result;
            }
        }

        return result;
    }

    /// <summary>Whether all points are on the wrong side of a ray from the middle.</summary>
    private static bool IsBeside(Vector2[] points, Vector2 middle, Vector2 ray, float side)
    {
        foreach (Vector2 point in points)
        {
            if (ray.Cross(point - middle) * side > -Tiny)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Two parts of a convex polygon, where the distance is positive and where it is negative.</summary>
    private static (List<Corner> Front, List<Corner> Back) Divide(List<Corner> polygon, Func<Corner, float> distance)
    {
        float[] sides = [.. polygon.Select(distance)];
        if (sides.All(side => side >= -Tiny))
        {
            return (polygon, []);
        }

        if (sides.All(side => side <= Tiny))
        {
            return ([], polygon);
        }

        List<Corner> front = [], back = [];
        for (int i = 0; i < polygon.Count; i++)
        {
            int next = (i + 1) % polygon.Count;
            if (sides[i] >= -Tiny)
            {
                front.Add(polygon[i]);
            }

            if (sides[i] <= Tiny)
            {
                back.Add(polygon[i]);
            }

            if ((sides[i] > Tiny && sides[next] < -Tiny) || (sides[i] < -Tiny && sides[next] > Tiny))
            {
                Corner middle = Corner.Between(polygon[i], polygon[next], sides[i] / (sides[i] - sides[next]));
                front.Add(middle);
                back.Add(middle);
            }
        }

        return (front, back);
    }

    /// <summary>Everything that was cut out of one wall, as one mesh for each ring.</summary>
    internal static ArrayMesh Join(IEnumerable<Piece> pieces)
    {
        var mesh = new ArrayMesh();
        List<Godot.Collections.Array> surfaces = [];
        foreach (Piece piece in pieces.Where(piece => piece.Triangles.Count > 0))
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = piece.Triangles.Select(corner => corner.Place).ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = piece.Triangles.Select(corner => corner.Normal).ToArray();
            arrays[(int)Mesh.ArrayType.Tangent] = piece.Triangles.SelectMany(corner => TangentOf(corner, Basis.Identity)).ToArray();
            arrays[(int)Mesh.ArrayType.Color] = piece.Triangles.Select(corner => corner.Color).ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = piece.Triangles.Select(corner => corner.Uv).ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, piece.Material);
            surfaces.Add(arrays);
        }

        RayScene.Keep(mesh, surface => surfaces[surface]);
        return mesh;
    }
}
