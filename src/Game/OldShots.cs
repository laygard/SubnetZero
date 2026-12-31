using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SubnetZero.Game;

/// <summary>A bullet hole that belongs to the map.</summary>
/// <param name="Size">Width of its picture in meters.</param>
public readonly record struct OldShot(Vector3 Place, Vector3 Normal, float Size);

/// <summary>
/// Takes the bullet holes out of the model of a map. There they are flat fans of triangles in one color (holes() in tools/assets/map_outskirts.py),
/// which look like stickers from nearby. <see cref="Impacts"/> draws them like those of the players instead.
/// </summary>
public static class OldShots
{
    /// <summary>The model gives the edge of the dark middle, the picture reaches much further.</summary>
    private const float Reach = 5.2f;

    /// <summary>A copy of a shape without them, or null if there are none. Does not touch the shape and may run in the background.</summary>
    internal static ImporterMesh? TakeOut(ImporterMesh shape, Transform3D place, List<OldShot> shots)
    {
        if (!Enumerable.Range(0, shape.GetSurfaceCount()).Any(index => IsWear(shape, index)))
        {
            return null;
        }

        var result = new ImporterMesh { ResourceName = shape.ResourceName };
        bool changed = false;
        for (int surface = 0; surface < shape.GetSurfaceCount(); surface++)
        {
            // A copy, because the shape hands out its own list.
            Godot.Collections.Array arrays = shape.GetSurfaceArrays(surface).Duplicate();
            changed |= IsWear(shape, surface) && TakeOut(arrays, place, shots);
            result.AddSurface(shape.GetSurfacePrimitiveType(surface), arrays, null, null, shape.GetSurfaceMaterial(surface), shape.GetSurfaceName(surface), shape.GetSurfaceFormat(surface));
        }

        return changed ? result : null;
    }

    private static bool IsWear(ImporterMesh shape, int surface) => shape.GetSurfaceMaterial(surface)?.ResourceName == PaintedSurface.Name && shape.GetSurfacePrimitiveType(surface) == Mesh.PrimitiveType.Triangles;

    private static bool TakeOut(Godot.Collections.Array arrays, Transform3D place, List<OldShot> shots)
    {
        Variant list = arrays[(int)Mesh.ArrayType.Index];
        Vector2[] pictures = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        if (list.VariantType != Variant.Type.PackedInt32Array || pictures.Length == 0)
        {
            return false;
        }

        int[] order = list.AsInt32Array();
        Vector3[] points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(), normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        List<int> kept = new(order.Length);
        // Triangles that share a corner belong to the same hole.
        Dictionary<int, HashSet<int>> holes = [];
        for (int i = 0; i + 2 < order.Length; i += 3)
        {
            (int a, int b, int c) = (order[i], order[i + 1], order[i + 2]);
            // Everything else on the sheet shows a part of its picture, a hole only one point.
            if (pictures[a].DistanceSquaredTo(pictures[b]) > 1e-10f || pictures[a].DistanceSquaredTo(pictures[c]) > 1e-10f)
            {
                kept.AddRange([a, b, c]);
                continue;
            }

            HashSet<int> hole = [a, b, c];
            foreach (HashSet<int> other in new[] { a, b, c }.Select(corner => holes.GetValueOrDefault(corner)).OfType<HashSet<int>>().Distinct().ToList())
            {
                hole.UnionWith(other);
            }

            foreach (int corner in hole)
            {
                holes[corner] = hole;
            }
        }

        if (holes.Count == 0)
        {
            return false;
        }

        foreach (HashSet<int> hole in holes.Values.Distinct())
        {
            Vector3 middle = hole.Aggregate(Vector3.Zero, (sum, corner) => sum + (place * points[corner])) / hole.Count;
            float[] far = [.. hole.Select(corner => (place * points[corner]).DistanceTo(middle)).Order()];
            // The inner ring of the fan comes right after its middle.
            shots.Add(new OldShot(middle, (place.Basis * normals[hole.First()]).Normalized(), far[Math.Min(3, far.Length - 1)] * Reach));
        }

        arrays[(int)Mesh.ArrayType.Index] = kept.Count > 0 ? kept.ToArray() : new[] { order[0], order[0], order[0] };
        return true;
    }
}
