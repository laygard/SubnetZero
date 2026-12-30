using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Takes the glass that can break out of the model of a map. <see cref="GlassPanes"/> draws it instead, every sheet on its own.</summary>
public static class GlassCutter
{
    /// <summary>What a sheet looks like.</summary>
    public sealed class Paint
    {
        private Vector4 m_Sum;
        private int m_Count;

        public Material? Material { get; private set; }

        /// <summary>Middle of the colors at its corners, in the way the renderer needs them.</summary>
        public Color Tint => m_Count == 0 ? Colors.White : new Color(m_Sum.X / m_Count, m_Sum.Y / m_Count, m_Sum.Z / m_Count, m_Sum.W / m_Count);

        internal void Add(Color color, Material? material)
        {
            m_Sum += new Vector4(color.R, color.G, color.B, color.A);
            m_Count++;
            Material ??= material;
        }
    }

    /// <summary>A copy of a shape without the glass, or null if there is none. Does not touch the shape and may run in the background.</summary>
    /// <param name="paints">One for each sheet. It stays empty if the sheet is not in this shape.</param>
    internal static ImporterMesh? Cut(ImporterMesh shape, Transform3D place, IReadOnlyList<MapPane> panes, Paint[] paints)
    {
        if (panes.Count == 0 || !Enumerable.Range(0, shape.GetSurfaceCount()).Any(index => IsGlass(shape.GetSurfaceMaterial(index))))
        {
            return null;
        }

        var result = new ImporterMesh { ResourceName = shape.ResourceName };
        bool changed = false;
        for (int surface = 0; surface < shape.GetSurfaceCount(); surface++)
        {
            Material? material = shape.GetSurfaceMaterial(surface);
            // A copy, because the shape hands out its own list.
            Godot.Collections.Array arrays = shape.GetSurfaceArrays(surface).Duplicate();
            Mesh.PrimitiveType kind = shape.GetSurfacePrimitiveType(surface);
            changed |= IsGlass(material) && kind == Mesh.PrimitiveType.Triangles && CutSurface(arrays, place, panes, material!, paints);
            result.AddSurface(kind, arrays, null, null, material, shape.GetSurfaceName(surface), shape.GetSurfaceFormat(surface));
        }

        return changed ? result : null;
    }

    private static bool IsGlass(Material? material) => PaneFinder.IsGlass(material?.ResourceName);

    private static bool CutSurface(Godot.Collections.Array arrays, Transform3D place, IReadOnlyList<MapPane> panes, Material material, Paint[] paints)
    {
        bool isClear = material.ResourceName == PaneFinder.Clear;
        Variant list = arrays[(int)Mesh.ArrayType.Index];
        if (list.VariantType != Variant.Type.PackedInt32Array)
        {
            return false;
        }

        int[] order = list.AsInt32Array();
        Vector3[] points = Array.ConvertAll(arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(), point => place * point);
        Color[] colors = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
        List<int> kept = new(order.Length);
        // Thousands of sheets and as many triangles: only those in the same cubic meter are compared.
        Dictionary<Vector3I, List<int>> cells = [];
        for (int k = 0; k < panes.Count; k++)
        {
            if (panes[k].IsClear == isClear)
            {
                Core.Aabb bounds = panes[k].Bounds;
                Vector3I low = CellOf(WorldView.ToGodot(bounds.Min) - (Vector3.One * 0.05f)), high = CellOf(WorldView.ToGodot(bounds.Max) + (Vector3.One * 0.05f));
                foreach ((int x, int y, int z) in from x in Enumerable.Range(low.X, high.X - low.X + 1) from y in Enumerable.Range(low.Y, high.Y - low.Y + 1) from z in Enumerable.Range(low.Z, high.Z - low.Z + 1) select (x, y, z))
                {
                    var cell = new Vector3I(x, y, z);
                    (cells.TryGetValue(cell, out List<int>? known) ? known : cells[cell] = []).Add(k);
                }
            }
        }

        for (int i = 0; i + 2 < order.Length; i += 3)
        {
            int found = -1;
            foreach (int k in cells.TryGetValue(CellOf(points[order[i]]), out List<int>? near) ? near : [])
            {
                found = found >= 0 ? found : IsOn(panes[k], points[order[i]]) && IsOn(panes[k], points[order[i + 1]]) && IsOn(panes[k], points[order[i + 2]]) ? k : -1;
            }

            for (int corner = i; corner < i + 3; corner++)
            {
                if (found < 0)
                {
                    kept.Add(order[corner]);
                }
                else
                {
                    paints[found].Add(colors.Length == 0 ? Colors.White : colors[order[corner]], material);
                }
            }
        }

        if (kept.Count == order.Length)
        {
            return false;
        }

        // Every surface keeps its number, so an empty one gets a triangle that nobody can see.
        arrays[(int)Mesh.ArrayType.Index] = kept.Count > 0 ? kept.ToArray() : new[] { order[0], order[0], order[0] };
        return true;
    }

    private static Vector3I CellOf(Vector3 point) => (Vector3I)point.Floor();

    private static bool IsOn(MapPane pane, Vector3 point)
    {
        const float room = 0.006f;
        System.Numerics.Vector3 away = new System.Numerics.Vector3(point.X, point.Y, point.Z) - pane.Center;
        return MathF.Abs(System.Numerics.Vector3.Dot(away, pane.Normal)) < 0.03f
            && MathF.Abs(System.Numerics.Vector3.Dot(away, pane.Right)) <= pane.HalfSize.X * (pane.HalfSize.X + room)
            && MathF.Abs(System.Numerics.Vector3.Dot(away, pane.Up)) <= pane.HalfSize.Y * (pane.HalfSize.Y + room);
    }
}
