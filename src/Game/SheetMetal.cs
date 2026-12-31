using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Divides the large triangles of a vehicle, so that its doors can bend. Otherwise a dent would only move their corners, and what is
/// behind them would come through. It looks exactly as before, and from far away the engine puts the triangles together again.
/// </summary>
public static class SheetMetal
{
    /// <summary>No side of a triangle is longer than this, in meters.</summary>
    private const float Longest = 0.13f;

    /// <summary>Does not touch the shape and may run in the background.</summary>
    public static ImporterMesh Refine(ImporterMesh shape)
    {
        var result = new ImporterMesh { ResourceName = shape.ResourceName };
        for (int i = 0; i < shape.GetSurfaceCount(); i++)
        {
            Godot.Collections.Array arrays = shape.GetSurfaceArrays(i).Duplicate();
            if (shape.GetSurfacePrimitiveType(i) == Mesh.PrimitiveType.Triangles && arrays[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.PackedInt32Array)
            {
                Divide(arrays);
            }

            result.AddSurface(shape.GetSurfacePrimitiveType(i), arrays, null, null, shape.GetSurfaceMaterial(i), shape.GetSurfaceName(i), shape.GetSurfaceFormat(i));
        }

        return result;
    }

    private static void Divide(Godot.Collections.Array arrays)
    {
        List<Vector3> points = [.. arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array()], normals = [.. arrays[(int)Mesh.ArrayType.Normal].AsVector3Array()];
        List<float> tangents = [.. arrays[(int)Mesh.ArrayType.Tangent].AsFloat32Array()];
        List<Vector2> uvs = [.. arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array()];
        List<Color> colors = [.. arrays[(int)Mesh.ArrayType.Color].AsColorArray()];
        int before = points.Count;
        Dictionary<(int, int), int> middles = [];
        List<int> done = [];
        Stack<(int A, int B, int C)> open = new();
        int[] order = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        for (int i = 0; i + 2 < order.Length; i += 3)
        {
            open.Push((order[i], order[i + 1], order[i + 2]));
            while (open.TryPop(out (int A, int B, int C) corners))
            {
                (int a, int b, int c) = corners;
                // Always the longest side first. Both triangles beside a side divide it at the same place, so no gap opens.
                float ab = points[a].DistanceSquaredTo(points[b]), bc = points[b].DistanceSquaredTo(points[c]), ca = points[c].DistanceSquaredTo(points[a]);
                float most = Mathf.Max(ab, Mathf.Max(bc, ca));
                if (most <= Longest * Longest)
                {
                    done.AddRange([a, b, c]);
                    continue;
                }

                (a, b, c) = most == ab ? (a, b, c) : most == bc ? (b, c, a) : (c, a, b);
                int middle = MiddleOf(a, b);
                open.Push((a, middle, c));
                open.Push((middle, b, c));
            }
        }

        if (points.Count == before)
        {
            return;
        }

        arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.Count == 0 ? default(Variant) : normals.ToArray();
        arrays[(int)Mesh.ArrayType.Tangent] = tangents.Count == 0 ? default(Variant) : tangents.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uvs.Count == 0 ? default(Variant) : uvs.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colors.Count == 0 ? default(Variant) : colors.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = done.ToArray();

        int MiddleOf(int a, int b)
        {
            (int, int) key = (Math.Min(a, b), Math.Max(a, b));
            if (middles.TryGetValue(key, out int known))
            {
                return known;
            }

            middles[key] = points.Count;
            points.Add((points[a] + points[b]) / 2);
            if (normals.Count > 0)
            {
                normals.Add((normals[a] + normals[b]).Normalized() is { } half && half != Vector3.Zero ? half : normals[a]);
            }

            if (tangents.Count > 0)
            {
                Vector3 along = (new Vector3(tangents[a * 4], tangents[(a * 4) + 1], tangents[(a * 4) + 2]) + new Vector3(tangents[b * 4], tangents[(b * 4) + 1], tangents[(b * 4) + 2])).Normalized();
                tangents.AddRange([along.X, along.Y, along.Z, tangents[(a * 4) + 3]]);
            }

            if (uvs.Count > 0)
            {
                uvs.Add((uvs[a] + uvs[b]) / 2);
            }

            if (colors.Count > 0)
            {
                colors.Add((colors[a] + colors[b]) / 2);
            }

            return points.Count - 1;
        }
    }
}
