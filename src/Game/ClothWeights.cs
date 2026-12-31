using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Writes into the cloth of a map model how far each of its corners may move, for the shader in <see cref="ClothSurface"/>.</summary>
public static class ClothWeights
{
    private const int Points = (int)Mesh.ArrayType.Vertex, Normals = (int)Mesh.ArrayType.Normal, Order = (int)Mesh.ArrayType.Index;

    /// <summary>
    /// Runs in the background. A map model is cut into fields, and the border can go through the middle of a parasol, so all of its shapes
    /// are looked at together.
    /// </summary>
    /// <returns>New shapes for those in which something moves.</returns>
    public static Dictionary<ImporterMesh, ImporterMesh> Add(IReadOnlyList<(ImporterMesh Shape, Transform3D Place)> shapes)
    {
        List<(ImporterMesh Shape, int Surface, Godot.Collections.Array Arrays, int Start)> cloths = [];
        List<System.Numerics.Vector3> points = [], normals = [];
        List<int> order = [];
        foreach ((ImporterMesh shape, Transform3D place) in shapes)
        {
            Basis turn = place.Basis.Inverse().Transposed();
            for (int i = 0; i < shape.GetSurfaceCount(); i++)
            {
                if (shape.GetSurfaceMaterial(i)?.ResourceName != ClothSurface.Name || shape.GetSurfacePrimitiveType(i) != Mesh.PrimitiveType.Triangles)
                {
                    continue;
                }

                // The array belongs to the model, and the uncut one is still asked for its surfaces.
                Godot.Collections.Array arrays = shape.GetSurfaceArrays(i).Duplicate();
                if (arrays[Order].VariantType == Variant.Type.PackedInt32Array && arrays[Normals].VariantType == Variant.Type.PackedVector3Array)
                {
                    int start = points.Count;
                    cloths.Add((shape, i, arrays, start));
                    points.AddRange(arrays[Points].AsVector3Array().Select(point => WorldView.ToCore(place * point)));
                    normals.AddRange(arrays[Normals].AsVector3Array().Select(normal => WorldView.ToCore(turn * normal)));
                    order.AddRange(arrays[Order].AsInt32Array().Select(corner => corner + start));
                }
            }
        }

        ClothFinder.Find([.. points], [.. normals], [.. order], out ClothCorner[] corners);
        Dictionary<ImporterMesh, ImporterMesh> result = [];
        foreach (IGrouping<ImporterMesh, (ImporterMesh Shape, int Surface, Godot.Collections.Array Arrays, int Start)> parts in cloths.GroupBy(cloth => cloth.Shape))
        {
            Dictionary<int, Godot.Collections.Array> changed = [];
            foreach ((_, int surface, Godot.Collections.Array arrays, int start) in parts)
            {
                ClothCorner[] own = corners[start..(start + arrays[Points].AsVector3Array().Length)];
                if (own.Any(corner => corner.Blast > 0))
                {
                    arrays[(int)Mesh.ArrayType.TexUV] = Array.ConvertAll(own, corner => new Vector2(corner.Wind, corner.Blast));
                    arrays[(int)Mesh.ArrayType.TexUV2] = Array.ConvertAll(own, corner => new Vector2(corner.Hold.X, corner.Hold.Y));
                    changed[surface] = arrays;
                }
            }

            if (changed.Count > 0)
            {
                result[parts.Key] = WithSurfaces(parts.Key, changed);
            }
        }

        return result;
    }

    private static ImporterMesh WithSurfaces(ImporterMesh old, Dictionary<int, Godot.Collections.Array> changed)
    {
        var result = new ImporterMesh();
        for (int i = 0; i < old.GetSurfaceCount(); i++)
        {
            result.AddSurface(old.GetSurfacePrimitiveType(i), changed.GetValueOrDefault(i) ?? old.GetSurfaceArrays(i), null, null, old.GetSurfaceMaterial(i), old.GetSurfaceName(i), old.GetSurfaceFormat(i));
        }

        return result;
    }
}
