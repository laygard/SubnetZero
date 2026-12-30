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

        /// <summary>How much of the sky a window of a house can mirror, up to 1. It takes the place of the alpha, which only clear glass needs.</summary>
        public float? Sky { get; set; }

        /// <summary>Middle of the colors at its corners, in the way the renderer needs them.</summary>
        public Color Tint => m_Count == 0 ? Colors.White : new Color(m_Sum.X / m_Count, m_Sum.Y / m_Count, m_Sum.Z / m_Count, Sky ?? (m_Sum.W / m_Count));

        internal void Add(Color color, Material? material)
        {
            m_Sum += new Vector4(color.R, color.G, color.B, color.A);
            m_Count++;
            Material ??= material;
        }
    }

    /// <summary>A copy of a shape without the glass, or null if there is none. Does not touch the shape and may run in the background.</summary>
    /// <param name="paints">One for each sheet. It stays empty if the sheet is not in this shape.</param>
    /// <param name="holes">Gets the black panes between the others, where the glass was gone from the start.</param>
    internal static ImporterMesh? Cut(ImporterMesh shape, Transform3D place, IReadOnlyList<MapPane> panes, Paint[] paints, List<MapPane> holes)
    {
        if (panes.Count == 0 || !Enumerable.Range(0, shape.GetSurfaceCount()).Any(index => IsGlass(shape.GetSurfaceMaterial(index)) || IsMark(shape.GetSurfaceMaterial(index)?.ResourceName) || IsDark(shape.GetSurfaceMaterial(index))))
        {
            return null;
        }

        Dictionary<Vector3I, List<int>> cells = CellsOf(panes);
        var result = new ImporterMesh { ResourceName = shape.ResourceName };
        bool changed = false;
        for (int surface = 0; surface < shape.GetSurfaceCount(); surface++)
        {
            Material? material = shape.GetSurfaceMaterial(surface);
            // A copy, because the shape hands out its own list.
            Godot.Collections.Array arrays = shape.GetSurfaceArrays(surface).Duplicate();
            Mesh.PrimitiveType kind = shape.GetSurfacePrimitiveType(surface);
            changed |= kind == Mesh.PrimitiveType.Triangles
                && ((IsGlass(material) && CutSurface(arrays, place, panes, cells, material!, paints)) || (IsMark(material?.ResourceName) && CutMarks(arrays, place, panes, cells)) || (IsDark(material) && CutHoles(arrays, place, panes, cells, holes)));
            result.AddSurface(kind, arrays, null, null, material, shape.GetSurfaceName(surface), shape.GetSurfaceFormat(surface));
        }

        return changed ? result : null;
    }

    private static bool IsGlass(Material? material) => PaneFinder.IsGlass(material?.ResourceName);

    /// <summary>Bullet holes and dirt that are painted on a window would hang in the air as soon as it falls, so they end at its edge.</summary>
    public static bool IsMark(string? name) => name is "decals" or "scars" or "wear" or "markings";

    /// <summary>The maps have these materials, too, where a pane is missing.</summary>
    private static bool IsDark(Material? material) => material?.ResourceName is "cloth" or "far";

    /// <summary>Takes out black rectangles that lie between the panes of a window.</summary>
    private static bool CutHoles(Godot.Collections.Array arrays, Transform3D place, IReadOnlyList<MapPane> panes, Dictionary<Vector3I, List<int>> cells, List<MapPane> holes)
    {
        // The simple renderer already got brighter numbers, see ModAssets.WithSrgbCorners.
        const float dark = 2.5f / 255;
        float black = RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility" ? new Color(dark, dark, dark).LinearToSrgb().R : dark;
        Variant list = arrays[(int)Mesh.ArrayType.Index];
        Color[] colors = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
        if (list.VariantType != Variant.Type.PackedInt32Array || colors.Length == 0)
        {
            return false;
        }

        int[] order = list.AsInt32Array();
        System.Numerics.Vector3[] points = Array.ConvertAll(arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(), point => WorldView.ToCore(place * point));
        List<int> kept = new(order.Length);
        for (int i = 0; i + 2 < order.Length; i += 3)
        {
            if (i + 5 < order.Length && Enumerable.Range(i, 6).All(IsBlack) && SheetAt(i) is MapPane hole
                && MathF.Min(hole.HalfSize.X, hole.HalfSize.Y) > 0.17f && MathF.Max(hole.HalfSize.X, hole.HalfSize.Y) < 1.3f && IsBesideGlass(hole))
            {
                holes.Add(hole);
                i += 3;
            }
            else
            {
                kept.AddRange([order[i], order[i + 1], order[i + 2]]);
            }
        }

        if (kept.Count == order.Length)
        {
            return false;
        }

        arrays[(int)Mesh.ArrayType.Index] = kept.Count > 0 ? kept.ToArray() : new[] { order[0], order[0], order[0] };
        return true;

        bool IsBlack(int corner)
        {
            Color color = colors[order[corner]];
            return MathF.Max(color.R, MathF.Max(color.G, color.B)) < black;
        }

        // Two triangles in a row. The renderer turns them the other way round than the file.
        MapPane? SheetAt(int first)
        {
            int[] corners = [order[first], order[first + 2], order[first + 1], order[first + 3], order[first + 5], order[first + 4]], own = [.. corners.Distinct()];
            return own.Length != 4 ? null : PaneFinder.Sheets(Array.ConvertAll(own, corner => points[corner]), Array.ConvertAll(corners, corner => Array.IndexOf(own, corner)), false).FirstOrDefault();
        }

        bool IsBesideGlass(MapPane hole)
        {
            Vector3 room = Vector3.One * 1.5f;
            (Vector3I low, Vector3I high) = (CellOf(WorldView.ToGodot(hole.Bounds.Min) - room), CellOf(WorldView.ToGodot(hole.Bounds.Max) + room));
            return (from x in Enumerable.Range(low.X, high.X - low.X + 1) from y in Enumerable.Range(low.Y, high.Y - low.Y + 1) from z in Enumerable.Range(low.Z, high.Z - low.Z + 1) select new Vector3I(x, y, z))
                .Any(cell => cells.TryGetValue(cell, out List<int>? near) && near.Exists(k => !panes[k].IsClear && System.Numerics.Vector3.Dot(panes[k].Normal, hole.Normal) > 0.99f
                    && MathF.Abs(System.Numerics.Vector3.Dot(panes[k].Center - hole.Center, hole.Normal)) < 0.05f));
        }
    }

    private static bool CutSurface(Godot.Collections.Array arrays, Transform3D place, IReadOnlyList<MapPane> panes, Dictionary<Vector3I, List<int>> cells, Material material, Paint[] paints)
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
        for (int i = 0; i + 2 < order.Length; i += 3)
        {
            int found = -1;
            foreach (int k in cells.TryGetValue(CellOf(points[order[i]]), out List<int>? near) ? near : [])
            {
                found = found >= 0 ? found : panes[k].IsClear == isClear && IsOn(panes[k], points[order[i]]) && IsOn(panes[k], points[order[i + 1]]) && IsOn(panes[k], points[order[i + 2]]) ? k : -1;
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

    /// <summary>Cuts the windows out of everything that is painted over them. New corners get the mean of what the old ones had.</summary>
    private static bool CutMarks(Godot.Collections.Array arrays, Transform3D place, IReadOnlyList<MapPane> panes, Dictionary<Vector3I, List<int>> cells)
    {
        Variant list = arrays[(int)Mesh.ArrayType.Index];
        if (list.VariantType != Variant.Type.PackedInt32Array)
        {
            return false;
        }

        int[] order = list.AsInt32Array();
        Vector3[] points = Array.ConvertAll(arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(), point => place * point);
        List<int> kept = new(order.Length);
        // The triangle that a new corner lies in, and how much it has of each of the three.
        List<(int First, Vector3 Share)> added = [];
        bool changed = false;
        for (int i = 0; i + 2 < order.Length; i += 3)
        {
            (Vector3 a, Vector3 b, Vector3 c) = (points[order[i]], points[order[i + 1]], points[order[i + 2]]);
            List<Vector3[]> rest = [[Vector3.Right, Vector3.Up, Vector3.Back]];
            bool cut = false;
            foreach (int k in Near(a.Min(b).Min(c), a.Max(b).Max(c)))
            {
                MapPane pane = panes[k];
                Vector3[] seen = [SeenFrom(pane, a), SeenFrom(pane, b), SeenFrom(pane, c)];
                if (seen.All(point => MathF.Abs(point.Z) < 0.05f) && seen.Min(point => point.X) < 1 && seen.Max(point => point.X) > -1 && seen.Min(point => point.Y) < 1 && seen.Max(point => point.Y) > -1)
                {
                    rest = [.. rest.SelectMany(piece => Outside(piece, seen))];
                    cut = true;
                }
            }

            if (!cut)
            {
                kept.AddRange([order[i], order[i + 1], order[i + 2]]);
                continue;
            }

            changed = true;
            foreach (Vector3[] piece in rest)
            {
                int first = points.Length + added.Count;
                added.AddRange(piece.Select(share => (i, share)));
                for (int corner = 1; corner + 1 < piece.Length; corner++)
                {
                    kept.AddRange([first, first + corner, first + corner + 1]);
                }
            }
        }

        if (!changed)
        {
            return false;
        }

        for (int kind = 0; kind < arrays.Count; kind++)
        {
            switch (arrays[kind].VariantType)
            {
                case Variant.Type.PackedVector3Array:
                    arrays[kind] = Grown(arrays[kind].AsVector3Array(), (u, v, w, share) => (u * share.X) + (v * share.Y) + (w * share.Z));
                    break;
                case Variant.Type.PackedVector2Array:
                    arrays[kind] = Grown(arrays[kind].AsVector2Array(), (u, v, w, share) => (u * share.X) + (v * share.Y) + (w * share.Z));
                    break;
                case Variant.Type.PackedColorArray:
                    arrays[kind] = Grown(arrays[kind].AsColorArray(), (u, v, w, share) => (u * share.X) + (v * share.Y) + (w * share.Z));
                    break;
                case Variant.Type.PackedFloat32Array:
                    // Tangents: four numbers for each corner. A flat mark has the same ones everywhere.
                    float[] old = arrays[kind].AsFloat32Array();
                    int wide = old.Length / points.Length;
                    arrays[kind] = old.Concat(added.SelectMany(corner => old.Skip(order[corner.First] * wide).Take(wide))).ToArray();
                    break;
            }
        }

        arrays[(int)Mesh.ArrayType.Index] = kept.Count > 0 ? kept.ToArray() : new[] { order[0], order[0], order[0] };
        return true;

        T[] Grown<T>(T[] old, Func<T, T, T, Vector3, T> mix) => old.Length == 0 ? old : [.. old, .. added.Select(corner => mix(old[order[corner.First]], old[order[corner.First + 1]], old[order[corner.First + 2]], corner.Share))];

        HashSet<int> Near(Vector3 low, Vector3 high)
        {
            HashSet<int> result = [];
            (Vector3I from, Vector3I to) = (CellOf(low), CellOf(high));
            for (int x = from.X; x <= to.X; x++)
            {
                for (int y = from.Y; y <= to.Y; y++)
                {
                    for (int z = from.Z; z <= to.Z; z++)
                    {
                        result.UnionWith(cells.TryGetValue(new Vector3I(x, y, z), out List<int>? found) ? found : []);
                    }
                }
            }

            return result;
        }
    }

    /// <summary>The edges of the sheet lie at -1 and 1, z is the distance from it in meters.</summary>
    private static Vector3 SeenFrom(MapPane pane, Vector3 point)
    {
        System.Numerics.Vector3 away = new System.Numerics.Vector3(point.X, point.Y, point.Z) - pane.Center;
        return new Vector3(
            System.Numerics.Vector3.Dot(away, pane.Right) / (pane.HalfSize.X * pane.HalfSize.X),
            System.Numerics.Vector3.Dot(away, pane.Up) / (pane.HalfSize.Y * pane.HalfSize.Y),
            System.Numerics.Vector3.Dot(away, pane.Normal));
    }

    /// <summary>What is left of a piece of a triangle around the sheet, at most four new pieces.</summary>
    /// <param name="piece">Shares of the three corners.</param>
    private static IEnumerable<Vector3[]> Outside(Vector3[] piece, Vector3[] corners)
    {
        for (int side = 0; side < 4 && piece.Length > 2; side++)
        {
            float[] far = [.. piece.Select(share =>
            {
                Vector3 at = (corners[0] * share.X) + (corners[1] * share.Y) + (corners[2] * share.Z);
                return (side < 2 ? at.X : at.Y) * (side % 2 == 0 ? 1 : -1) - 1;
            })];
            List<Vector3> outer = [], inner = [];
            for (int i = 0; i < piece.Length; i++)
            {
                int next = (i + 1) % piece.Length;
                (far[i] > 0 ? outer : inner).Add(piece[i]);
                if (far[i] > 0 != far[next] > 0)
                {
                    Vector3 cross = piece[i].Lerp(piece[next], far[i] / (far[i] - far[next]));
                    outer.Add(cross);
                    inner.Add(cross);
                }
            }

            if (outer.Count > 2)
            {
                yield return [.. outer];
            }

            piece = [.. inner];
        }
    }

    private static Vector3I CellOf(Vector3 point) => (Vector3I)point.Floor();

    /// <summary>Thousands of sheets and as many triangles: only those in the same cubic meter are compared.</summary>
    private static Dictionary<Vector3I, List<int>> CellsOf(IReadOnlyList<MapPane> panes)
    {
        Dictionary<Vector3I, List<int>> cells = [];
        for (int k = 0; k < panes.Count; k++)
        {
            Core.Aabb bounds = panes[k].Bounds;
            Vector3I low = CellOf(WorldView.ToGodot(bounds.Min) - (Vector3.One * 0.05f)), high = CellOf(WorldView.ToGodot(bounds.Max) + (Vector3.One * 0.05f));
            foreach ((int x, int y, int z) in from x in Enumerable.Range(low.X, high.X - low.X + 1) from y in Enumerable.Range(low.Y, high.Y - low.Y + 1) from z in Enumerable.Range(low.Z, high.Z - low.Z + 1) select (x, y, z))
            {
                var cell = new Vector3I(x, y, z);
                (cells.TryGetValue(cell, out List<int>? known) ? known : cells[cell] = []).Add(k);
            }
        }

        return cells;
    }

    private static bool IsOn(MapPane pane, Vector3 point)
    {
        const float room = 0.006f;
        System.Numerics.Vector3 away = new System.Numerics.Vector3(point.X, point.Y, point.Z) - pane.Center;
        return MathF.Abs(System.Numerics.Vector3.Dot(away, pane.Normal)) < 0.03f
            && MathF.Abs(System.Numerics.Vector3.Dot(away, pane.Right)) <= pane.HalfSize.X * (pane.HalfSize.X + room)
            && MathF.Abs(System.Numerics.Vector3.Dot(away, pane.Up)) <= pane.HalfSize.Y * (pane.HalfSize.Y + room);
    }
}
