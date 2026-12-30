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

    /// <summary>One corner of a triangle, in the space of the map.</summary>
    internal readonly record struct Corner(Vector3 Place, Vector3 Normal, Vector4 Tangent, Color Color, Vector2 Uv)
    {
        public static Corner Between(in Corner a, in Corner b, float share) => new(
            a.Place.Lerp(b.Place, share), a.Normal.Lerp(b.Normal, share).Normalized(), a.Tangent.Lerp(b.Tangent, share), a.Color.Lerp(b.Color, share), a.Uv.Lerp(b.Uv, share));
    }

    /// <summary>What was cut out of one surface.</summary>
    internal sealed record Piece(Breach Breach, int Ring, Material? Material, List<Corner> Triangles);

    /// <summary>Changes the meshes of a model and returns what is missing now.</summary>
    /// <param name="lines">For every breakable wall the lines to cut along, from the smallest to the largest. Ring 0 is inside of the first one.</param>
    internal static List<Piece> Cut(Node3D model, IReadOnlyList<(Breach Breach, WallLine[] Lines)> lines)
    {
        List<Piece> pieces = [];
        foreach (MeshInstance3D node in ModAssets.FindAll<MeshInstance3D>(model).ToList())
        {
            if (node.Mesh is not ArrayMesh mesh)
            {
                continue;
            }

            Transform3D place = PlaceOf(node, model);
            Godot.Aabb bounds = place * mesh.GetAabb();
            List<(Breach Breach, WallLine[] Lines, Godot.Aabb Bounds)> near = [.. lines.Select(entry => (entry.Breach, entry.Lines, Bounds: BoundsOf(entry.Breach, entry.Lines))).Where(entry => entry.Bounds.Intersects(bounds))];
            if (near.Count > 0)
            {
                CutMesh(node, mesh, place, near, pieces);
            }
        }

        return pieces;
    }

    private static Transform3D PlaceOf(Node3D node, Node3D model)
    {
        Transform3D place = node.Transform;
        for (Node? parent = node == model ? null : node.GetParent(); parent is Node3D above; parent = above == model ? null : above.GetParent())
        {
            place = above.Transform * place;
        }

        return place;
    }

    private static Godot.Aabb BoundsOf(Breach breach, WallLine[] lines)
    {
        float depth = breach.HalfDepth + Margin;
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

    private static void CutMesh(MeshInstance3D node, ArrayMesh mesh, Transform3D place, List<(Breach Breach, WallLine[] Lines, Godot.Aabb Bounds)> near, List<Piece> pieces)
    {
        var result = new ArrayMesh { ResourceName = mesh.ResourceName };
        List<Material?> overrides = [];
        bool changed = false;
        for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
        {
            Godot.Collections.Array arrays = mesh.SurfaceGetArrays(surface);
            Mesh.PrimitiveType kind = mesh.SurfaceGetPrimitiveType(surface);
            bool any = false;
            if (kind == Mesh.PrimitiveType.Triangles && arrays.Count > 0)
            {
                Material? material = node.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
                any = CutSurface(arrays, place, near, material, pieces);
            }

            changed |= any;
            if (arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length == 0 || (arrays[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.PackedInt32Array && arrays[(int)Mesh.ArrayType.Index].AsInt32Array().Length == 0))
            {
                continue;
            }

            result.AddSurfaceFromArrays(kind, arrays);
            result.SurfaceSetMaterial(result.GetSurfaceCount() - 1, mesh.SurfaceGetMaterial(surface));
            overrides.Add(node.GetSurfaceOverrideMaterial(surface));
        }

        if (!changed)
        {
            return;
        }

        // The mesh may belong to other copies of the model, so it gets a new one.
        node.Mesh = result;
        for (int i = 0; i < overrides.Count; i++)
        {
            node.SetSurfaceOverrideMaterial(i, overrides[i]);
        }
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
        List<int> kept = new(order.Length);
        List<Corner> added = [];
        for (int i = 0; i + 2 < order.Length; i += 3)
        {
            Vector3 a = placed[order[i]], b = placed[order[i + 1]], c = placed[order[i + 2]];
            Vector3 low = a.Min(b).Min(c), high = a.Max(b).Max(c);
            int hit = near.FindIndex(entry => Overlap(entry.Bounds, low, high));
            if (hit < 0)
            {
                kept.AddRange([order[i], order[i + 1], order[i + 2]]);
                continue;
            }

            List<List<Corner>> open = [[CornerAt(order[i]), CornerAt(order[i + 1]), CornerAt(order[i + 2])]];
            bool touched = false;
            for (; hit >= 0 && hit < near.Count; hit++)
            {
                (Breach breach, WallLine[] lines, Godot.Aabb bounds) = near[hit];
                if (!Overlap(bounds, low, high))
                {
                    continue;
                }

                List<List<Corner>> outside = [];
                foreach (List<Corner> polygon in open)
                {
                    touched |= Split(breach, lines, polygon, outside, (ring, inside) => Collect(breach, ring, inside));
                }

                open = outside;
            }

            if (!touched)
            {
                kept.AddRange([order[i], order[i + 1], order[i + 2]]);
                continue;
            }

            open.ForEach(polygon => AddFan(polygon, added));
        }

        if (kept.Count == order.Length)
        {
            return false;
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
        float depth = breach.HalfDepth + Margin;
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
        bool any = false;
        for (int i = 0; i < line.Points.Length; i++)
        {
            Vector2 from = line.Points[i], to = line.Points[(i + 1) % line.Points.Length];
            Vector2 first = (from - line.Middle).Normalized(), second = (to - line.Middle).Normalized(), edge = (to - from).Normalized();
            if (first.Cross(second) < 1e-7f)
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
        }

        return mesh;
    }
}
