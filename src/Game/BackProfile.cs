using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Backs are different: some carry a pack, others are flat. What is worn behind the chest is moved so that it just lies on the back,
/// instead of floating behind it or being stuck in it.
/// </summary>
internal static class BackProfile
{
    private const float Slice = 0.05f;
    private const float Lowest = -0.4f;
    private const int Slices = 9;
    private const float HalfWidth = 0.05f;
    private const float MostMove = 0.25f;
    private const float StrapDepth = 0.004f;

    /// <summary>The same for every copy of a figure. Forgotten together with it.</summary>
    private static readonly ConditionalWeakTable<Mesh, Dictionary<int, float?[]>> m_Known = [];

    /// <summary>How far a thing has to move backwards. 0 for everything that is not completely behind the chest.</summary>
    /// <param name="thing">Seen from the bone, upright.</param>
    /// <param name="offset">Of the thing from the bone.</param>
    public static float MoveFor(Node3D figure, Vector3 bone, Node3D thing, Vector3 offset)
    {
        // The cloth moves, and only something stiff can lie on a back.
        List<Vector3> stiff = [];
        ModAssets.ForEachSurface(thing, (mesh, index, name, _) =>
        {
            if (name != FlagCloth.Cloth)
            {
                Transform3D place = PlaceIn(mesh, thing);
                stiff.AddRange(mesh.Mesh.SurfaceGetArrays(index)[(int)Mesh.ArrayType.Vertex].AsVector3Array().Select(point => (place * point) + offset));
            }
        });
        List<Vector3> near = stiff.Where(point => SliceOf(point.Y) is >= 0 and < Slices).ToList();
        if (near.Count == 0 || near.Min(point => point.Z) <= 0)
        {
            return 0;
        }

        float middle = near.Average(point => point.X);
        float?[] back = Back(figure, bone, middle);
        float gap = float.MaxValue;
        foreach (IGrouping<int, Vector3> slice in near.GroupBy(point => SliceOf(point.Y)))
        {
            gap = back[slice.Key] is float behind ? Mathf.Min(gap, slice.Min(point => point.Z) - behind) : gap;
        }

        return gap == float.MaxValue ? 0 : Mathf.Clamp(-gap - StrapDepth, -MostMove, MostMove);
    }

    private static int SliceOf(float height) => Mathf.FloorToInt((height - Lowest) / Slice);

    private static float?[] Back(Node3D figure, Vector3 bone, float middle)
    {
        var result = new float?[Slices];
        foreach (MeshInstance3D part in ModAssets.FindAll<MeshInstance3D>(figure).Where(part => part.Skin is not null && part.Mesh is not null))
        {
            Dictionary<int, float?[]> known = m_Known.GetOrCreateValue(part.Mesh);
            int key = Mathf.RoundToInt(middle * 50);
            if (!known.TryGetValue(key, out float?[]? slices))
            {
                known[key] = slices = Measure(part.Mesh, bone, middle);
            }

            for (int i = 0; i < Slices; i++)
            {
                result[i] = slices[i] is float depth && (result[i] is not float other || depth > other) ? depth : result[i];
            }
        }

        return result;
    }

    private static float?[] Measure(Mesh mesh, Vector3 bone, float middle)
    {
        var result = new float?[Slices];
        for (int i = 0; i < mesh.GetSurfaceCount(); i++)
        {
            foreach (Vector3 corner in mesh.SurfaceGetArrays(i)[(int)Mesh.ArrayType.Vertex].AsVector3Array())
            {
                Vector3 point = corner - bone;
                int slice = SliceOf(point.Y);
                if (slice is >= 0 and < Slices && Mathf.Abs(point.X - middle) < HalfWidth && (result[slice] is not float depth || point.Z > depth))
                {
                    result[slice] = point.Z;
                }
            }
        }

        return result;
    }

    private static Transform3D PlaceIn(Node3D part, Node3D root)
    {
        Transform3D place = Transform3D.Identity;
        for (Node3D? node = part; node is not null && node != root; node = node.GetParent() as Node3D)
        {
            place = node.Transform * place;
        }

        return place;
    }
}
