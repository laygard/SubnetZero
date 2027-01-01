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

    /// <summary>Pictures of dirt on the sides of a thing are a little longer than the side.</summary>
    private static readonly Vector3 m_MarkSpare = new(0.12f, 0, 0.12f);

    /// <summary>The ground below a thing, and stains on it, stay where they are.</summary>
    private const float GroundMeters = 0.02f;

    /// <summary>What lies this close to the edge of a thing and looks towards it is the wall behind it.</summary>
    private const float WallMeters = 0.016f;

    private const int Nobody = int.MinValue;

    /// <summary>Dirt gathers on the ground along the foot of a thing. Without the thing there would be an empty frame of it.</summary>
    private const float HemMeters = 1;

    /// <summary>The number under which the dirt around a thing is found among the shapes. Its own shape has the number of the thing.</summary>
    public static int HemOf(int thing) => -1 - thing;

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
        // Plants and tarpaulins look everywhere.
        bool isSoft = material?.ResourceName is "fronds" or "leaves" or "wire" or "cloth";
        bool isMark = GlassCutter.IsMark(material?.ResourceName);
        Dictionary<int, int> hems = isMark ? HemsOf(points, order, things) : [];
        for (int i = 0; i + 2 < order.Length; i += 3)
        {
            Vector3 a = points[order[i]], b = points[order[i + 1]], c = points[order[i + 2]];
            int owner = hems.TryGetValue(order[i], out int hem) ? HemOf(hem) : OwnerOf(a, b, c);
            if (owner == Nobody)
            {
                kept.AddRange([order[i], order[i + 1], order[i + 2]]);
                continue;
            }

            Part part = finds.PartOf(owner, material);
            for (int corner = 0; corner < 3; corner++)
            {
                part.Order.Add(Take(part, order[i + corner], isMark ? owner : Nobody));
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
            int best = Nobody;
            float least = float.MaxValue;
            foreach ((int index, Vector3 from, Vector3 to) in near)
            {
                // Godot counts corners clockwise, so this points out of the thing.
                Vector3 outward = (c - a).Cross(b - a).Normalized();
                Vector3 wide = isMark && LiesOn(low, high, outward, from + spare, to - spare) ? m_MarkSpare : Vector3.Zero;
                if (low.X < from.X - wide.X || low.Y < from.Y || low.Z < from.Z - wide.Z || high.X > to.X + wide.X || high.Y > to.Y || high.Z > to.Z + wide.Z)
                {
                    continue;
                }

                if (high.Y < from.Y + Spare + GroundMeters && outward.Y > -0.5f)
                {
                    continue;
                }

                if (!isSoft && LooksInward(low, high, outward, from + spare, to - spare))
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

        int Take(Part part, int corner, int owner)
        {
            if (part.Known.TryGetValue(corner, out int known))
            {
                return known;
            }

            int number = part.Points.Count;
            part.Known[corner] = number;
            part.Points.Add(owner < 0 ? points[corner] : Trimmed(points[corner], finds.Map.Things[owner].Bounds));
            part.Normals.Add(normals.Length == 0 ? Vector3.Up : (place.Basis * normals[corner]).Normalized());
            Vector3 along = tangents.Length == 0 ? Vector3.Right : (place.Basis * new Vector3(tangents[corner * 4], tangents[(corner * 4) + 1], tangents[(corner * 4) + 2])).Normalized();
            part.Tangents.AddRange([along.X, along.Y, along.Z, tangents.Length == 0 ? 1 : tangents[(corner * 4) + 3]]);
            part.Colors.Add(colors.Length == 0 ? Godot.Colors.White : colors[corner]);
            part.Uvs.Add(uvs.Length == 0 ? Vector2.Zero : uvs[corner]);
            return number;
        }
    }

    /// <summary>Pictures that lie flat on the ground with one side along the foot of a thing: the number of the thing for each of their corners.</summary>
    private static Dictionary<int, int> HemsOf(Vector3[] points, int[] order, List<(int Index, Vector3 Low, Vector3 High)> things)
    {
        // Triangles with a common corner are one picture.
        Dictionary<int, int> parents = [];
        for (int i = 0; i + 2 < order.Length; i += 3)
        {
            Vector3 a = points[order[i]], b = points[order[i + 1]], c = points[order[i + 2]];
            if ((c - a).Cross(b - a).Normalized().Y > 0.9f)
            {
                parents[RootOf(order[i + 1])] = RootOf(order[i]);
                parents[RootOf(order[i + 2])] = RootOf(order[i]);
            }
        }

        Dictionary<int, int> result = [];
        foreach (IGrouping<int, int> picture in parents.Keys.ToList().GroupBy(RootOf))
        {
            Vector3[] corners = [.. picture.Select(corner => points[corner])];
            if (corners.Length is < 4 or > 64)
            {
                continue;
            }

            Vector3 low = corners.Aggregate((one, other) => one.Min(other)), high = corners.Aggregate((one, other) => one.Max(other)), middle = (low + high) / 2;
            foreach ((int index, Vector3 from, Vector3 to) in things)
            {
                if (Mathf.Abs(middle.Y - from.Y) > 0.1f)
                {
                    continue;
                }

                // Its near side lies right at the foot, the rest in front of it.
                bool along = middle.Z > from.Z && middle.Z < to.Z && (Lies(low.X - to.X, high.X - to.X) || Lies(from.X - high.X, from.X - low.X));
                bool across = middle.X > from.X && middle.X < to.X && (Lies(low.Z - to.Z, high.Z - to.Z) || Lies(from.Z - high.Z, from.Z - low.Z));
                if (along || across)
                {
                    foreach (int corner in picture)
                    {
                        result[corner] = index;
                    }

                    break;
                }
            }
        }

        return result;

        static bool Lies(float near, float far) => near is > -0.12f and < 0.07f && far is > 0.1f and < HemMeters;

        int RootOf(int corner)
        {
            int root = corner;
            while (parents.TryGetValue(root, out int next) && next != root)
            {
                root = next;
            }

            parents[corner] = root;
            return root;
        }
    }

    /// <summary>The wall that a thing stands at stays when the thing flies away. The same rule as in tools/assets/map_finish.py.</summary>
    private static bool LooksInward(Vector3 low, Vector3 high, Vector3 outward, Vector3 from, Vector3 to)
    {
        for (int axis = 0; axis < 3; axis += 2)
        {
            if ((outward[axis] < -0.5f && low[axis] > to[axis] - WallMeters) || (outward[axis] > 0.5f && high[axis] < from[axis] + WallMeters))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether something flat and upright is right on one of the sides of a thing.</summary>
    private static bool LiesOn(Vector3 low, Vector3 high, Vector3 outward, Vector3 from, Vector3 to)
    {
        const float near = 0.03f;
        return (outward.X > 0.9f && Mathf.Abs(low.X - to.X) < near) || (outward.X < -0.9f && Mathf.Abs(high.X - from.X) < near)
            || (outward.Z > 0.9f && Mathf.Abs(low.Z - to.Z) < near) || (outward.Z < -0.9f && Mathf.Abs(high.Z - from.Z) < near);
    }

    /// <summary>In the air nothing may stand out beyond the edge.</summary>
    private static Vector3 Trimmed(Vector3 point, in Core.Aabb bounds)
    {
        const float above = 0.012f;
        return new Vector3(Mathf.Clamp(point.X, bounds.Min.X - above, bounds.Max.X + above), point.Y, Mathf.Clamp(point.Z, bounds.Min.Z - above, bounds.Max.Z + above));
    }

    /// <summary>One shape for every thing that was found, in the space of the map. Things without a picture are missing.</summary>
    public static Dictionary<int, ImporterMesh> Join(Finds finds)
    {
        Dictionary<int, ImporterMesh> result = [];
        foreach ((int index, List<Part> parts) in finds.Parts)
        {
            if (index >= 0 && finds.Map.Things[index].Kind == ThingKind.Crate)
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
            // Not the place: cloth reads this as how far the wind moves it, and a tarpaulin on a crate became a spike of several meters.
            part.Uvs.Add(Vector2.Zero);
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
