using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Takes the crates and parasols that explosions can push around out of the model of a map, so that they can move. Works with every
/// model, also of maps from mods: whatever lies completely in the space of a thing belongs to it.
/// </summary>
public static class ThingCutter
{
    /// <summary>Lids, handles and boards that lie askew stick out a little.</summary>
    private const float Spare = 0.08f;

    /// <summary>The ground below a thing, and stains on it, stay where they are.</summary>
    private const float GroundMeters = 0.02f;

    /// <summary>One surface of a thing, in the space of the map.</summary>
    internal sealed class Part(Material? material)
    {
        public Material? Material { get; } = material;
        public List<Vector3> Points { get; } = [];
        public List<Vector3> Normals { get; } = [];
        public List<float> Tangents { get; } = [];
        public List<Color> Colors { get; } = [];
        public List<Vector2> Uvs { get; } = [];
        public List<int> Order { get; } = [];

        /// <summary>Numbers of the corners that come from the surface that is being cut.</summary>
        public Dictionary<int, int> Known { get; } = [];
    }

    /// <summary>What was found so far, for every thing of the map.</summary>
    public sealed class Finds(GameMap map)
    {
        internal GameMap Map { get; } = map;
        private readonly Dictionary<(int Thing, string Name), Part> m_Parts = [];

        /// <summary>For the light: colors at the corners are only known if every surface has them.</summary>
        internal Dictionary<int, List<Part>> Parts => m_Parts.GroupBy(entry => entry.Key.Thing).ToDictionary(group => group.Key, group => group.Select(entry => entry.Value).ToList());

        internal bool Any => m_Parts.Count > 0;

        internal Part PartOf(int thing, Material? material)
        {
            (int, string) key = (thing, material?.ResourceName ?? "");
            if (!m_Parts.TryGetValue(key, out Part? part))
            {
                m_Parts[key] = part = new Part(material);
            }

            return part;
        }

        internal void NextSurface()
        {
            foreach (Part part in m_Parts.Values)
            {
                part.Known.Clear();
            }
        }
    }

    /// <summary>A copy of a shape without the things, or null if there are none in it. Does not touch the shape and may run in the background.</summary>
    /// <param name="place">Where the shape is on the map.</param>
    public static ImporterMesh? Cut(ImporterMesh shape, Transform3D place, Finds finds)
    {
        List<(int Index, Vector3 Low, Vector3 High)> things = [.. finds.Map.Things.Select((thing, index) => (index, thing)).Where(entry => entry.thing.Kind is ThingKind.Crate or ThingKind.Parasol)
            .Select(entry => (entry.index, WorldView.ToGodot(entry.thing.Bounds.Min), WorldView.ToGodot(entry.thing.Bounds.Max)))];
        if (things.Count == 0)
        {
            return null;
        }

        var result = new ImporterMesh { ResourceName = shape.ResourceName };
        bool changed = false;
        for (int surface = 0; surface < shape.GetSurfaceCount(); surface++)
        {
            // A copy, because the shape hands out its own list.
            Godot.Collections.Array arrays = shape.GetSurfaceArrays(surface).Duplicate();
            Mesh.PrimitiveType kind = shape.GetSurfacePrimitiveType(surface);
            changed |= kind == Mesh.PrimitiveType.Triangles && arrays.Count > 0 && CutSurface(arrays, place, things, shape.GetSurfaceMaterial(surface), finds);
            result.AddSurface(kind, arrays, null, null, shape.GetSurfaceMaterial(surface), shape.GetSurfaceName(surface), shape.GetSurfaceFormat(surface));
        }

        return changed ? result : null;
    }

    private static bool CutSurface(Godot.Collections.Array arrays, Transform3D place, List<(int Index, Vector3 Low, Vector3 High)> things, Material? material, Finds finds)
    {
        Vector3[] points = Array.ConvertAll(arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(), point => place * point);
        if (points.Length == 0)
        {
            return false;
        }

        (Vector3 start, Vector3 end) = (points[0], points[0]);
        foreach (Vector3 point in points)
        {
            (start, end) = (start.Min(point), end.Max(point));
        }

        var spare = new Vector3(Spare, Spare, Spare);
        (int Index, Vector3 Low, Vector3 High)[] near = [.. things.Select(thing => (thing.Index, thing.Low - spare, thing.High + spare))
            .Where(thing => thing.Item2.X < end.X && thing.Item3.X > start.X && thing.Item2.Y < end.Y && thing.Item3.Y > start.Y && thing.Item2.Z < end.Z && thing.Item3.Z > start.Z)];
        if (near.Length == 0)
        {
            return false;
        }

        Vector3[] normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        float[] tangents = arrays[(int)Mesh.ArrayType.Tangent].AsFloat32Array();
        Color[] colors = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
        Vector2[] uvs = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        Variant list = arrays[(int)Mesh.ArrayType.Index];
        int[] order = list.VariantType == Variant.Type.PackedInt32Array ? list.AsInt32Array() : [.. Enumerable.Range(0, points.Length)];
        List<int> kept = new(order.Length);
        finds.NextSurface();
        for (int i = 0; i + 2 < order.Length; i += 3)
        {
            Vector3 a = points[order[i]], b = points[order[i + 1]], c = points[order[i + 2]];
            int owner = OwnerOf(a, b, c);
            if (owner < 0)
            {
                kept.AddRange([order[i], order[i + 1], order[i + 2]]);
                continue;
            }

            Part part = finds.PartOf(owner, material);
            for (int corner = 0; corner < 3; corner++)
            {
                part.Order.Add(Take(part, order[i + corner]));
            }
        }

        if (kept.Count == order.Length)
        {
            return false;
        }

        if (kept.Count == 0)
        {
            // Every surface keeps its number, so an empty one gets a triangle that nobody can see.
            kept.AddRange([order[0], order[0], order[0]]);
        }

        arrays[(int)Mesh.ArrayType.Index] = kept.ToArray();
        return true;

        int OwnerOf(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 low = a.Min(b).Min(c), high = a.Max(b).Max(c);
            int best = -1;
            float least = float.MaxValue;
            foreach ((int index, Vector3 from, Vector3 to) in near)
            {
                if (low.X < from.X || low.Y < from.Y || low.Z < from.Z || high.X > to.X || high.Y > to.Y || high.Z > to.Z)
                {
                    continue;
                }

                // Godot counts corners clockwise, so this points out of the thing.
                Vector3 outward = (c - a).Cross(b - a).Normalized();
                if (high.Y < from.Y + Spare + GroundMeters && outward.Y > -0.5f)
                {
                    continue;
                }

                // Where two of them touch, a side belongs to the one that it encloses.
                Vector3 inside = ((a + b + c) / 3) - (outward * 0.04f), away = (from + spare - inside).Max(inside - (to - spare)).Max(Vector3.Zero);
                float distance = away.LengthSquared();
                if (distance < least)
                {
                    (best, least) = (index, distance);
                }
            }

            return best;
        }

        int Take(Part part, int corner)
        {
            if (part.Known.TryGetValue(corner, out int known))
            {
                return known;
            }

            int number = part.Points.Count;
            part.Known[corner] = number;
            part.Points.Add(points[corner]);
            part.Normals.Add(normals.Length == 0 ? Vector3.Up : (place.Basis * normals[corner]).Normalized());
            Vector3 along = tangents.Length == 0 ? Vector3.Right : (place.Basis * new Vector3(tangents[corner * 4], tangents[(corner * 4) + 1], tangents[(corner * 4) + 2])).Normalized();
            part.Tangents.AddRange([along.X, along.Y, along.Z, tangents.Length == 0 ? 1 : tangents[(corner * 4) + 3]]);
            part.Colors.Add(colors.Length == 0 ? Godot.Colors.White : colors[corner]);
            part.Uvs.Add(uvs.Length == 0 ? Vector2.Zero : uvs[corner]);
            return number;
        }
    }

    /// <summary>One shape for every thing that was found, in the space of the map. Things without a picture are missing.</summary>
    public static Dictionary<int, ImporterMesh> Join(Finds finds)
    {
        Dictionary<int, ImporterMesh> result = [];
        foreach ((int index, List<Part> parts) in finds.Parts)
        {
            if (finds.Map.Things[index].Kind == ThingKind.Crate)
            {
                AddBottom(finds.Map.Things[index], parts.MaxBy(AreaOf)!);
            }

            var shape = new ImporterMesh();
            foreach (Part part in parts)
            {
                var arrays = new Godot.Collections.Array();
                arrays.Resize((int)Mesh.ArrayType.Max);
                arrays[(int)Mesh.ArrayType.Vertex] = part.Points.ToArray();
                arrays[(int)Mesh.ArrayType.Normal] = part.Normals.ToArray();
                arrays[(int)Mesh.ArrayType.Tangent] = part.Tangents.ToArray();
                arrays[(int)Mesh.ArrayType.Color] = part.Colors.ToArray();
                arrays[(int)Mesh.ArrayType.TexUV] = part.Uvs.ToArray();
                arrays[(int)Mesh.ArrayType.Index] = part.Order.ToArray();
                shape.AddSurface(Mesh.PrimitiveType.Triangles, arrays, null, null, part.Material);
            }

            result[index] = shape;
        }

        return result;
    }

    private static float AreaOf(Part part)
    {
        float area = 0;
        for (int i = 0; i + 2 < part.Order.Count; i += 3)
        {
            Vector3 first = part.Points[part.Order[i]];
            area += (part.Points[part.Order[i + 1]] - first).Cross(part.Points[part.Order[i + 2]] - first).Length();
        }

        return area;
    }

    /// <summary>Models leave out what lies on the ground. A little further inside, so that a real bottom hides it.</summary>
    private static void AddBottom(MapThing thing, Part part)
    {
        const float inset = 0.03f, above = 0.012f;
        Vector3 low = WorldView.ToGodot(thing.Bounds.Min), high = WorldView.ToGodot(thing.Bounds.Max);
        Color middle = part.Colors.Aggregate(new Color(0, 0, 0, 0), (sum, color) => sum + color) / part.Colors.Count;
        // The last channel says which way boards run, and only some values mean something.
        middle.A = part.Colors.GroupBy(color => Mathf.Snapped(color.A, 0.01f)).MaxBy(group => group.Count())!.First().A;
        int start = part.Points.Count;
        foreach ((float x, float z) in new[] { (low.X + inset, low.Z + inset), (high.X - inset, low.Z + inset), (high.X - inset, high.Z - inset), (low.X + inset, high.Z - inset) })
        {
            part.Points.Add(new Vector3(x, low.Y + above, z));
            part.Normals.Add(Vector3.Down);
            part.Tangents.AddRange([1, 0, 0, 1]);
            part.Colors.Add(middle);
            part.Uvs.Add(new Vector2(x, z));
        }

        // Clockwise as seen from below
        part.Order.AddRange([start, start + 2, start + 1, start, start + 3, start + 2]);
        if ((part.Points[start + 1] - part.Points[start]).Cross(part.Points[start + 2] - part.Points[start]).Dot(Vector3.Down) < 0)
        {
            part.Order.RemoveRange(part.Order.Count - 6, 6);
            part.Order.AddRange([start, start + 1, start + 2, start, start + 2, start + 3]);
        }
    }
}
