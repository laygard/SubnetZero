using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Cuts the model of a loose thing into the parts it breaks into. They fit together and keep the picture of the model.
/// Only needs the shapes as they were read from the file, so it can run in the background.
/// </summary>
public static class ShardCutter
{
    /// <summary>One part. Its shape lies around the point where it balances, and Center says where that is on the whole model.</summary>
    /// <param name="Surfaces">Number of the surface each part of the shape comes from, or -1 for a fresh break.</param>
    /// <param name="Tips">Corners that stick out the most, seen from there. It falls and lies on them.</param>
    public sealed record Shard(ArrayMesh Shape, IReadOnlyList<int> Surfaces, Vector3 Center, Vector3 Size, float Share, Vector3[] Tips);

    /// <summary>One surface of the model.</summary>
    /// <param name="Place">From the shape to the model.</param>
    public readonly record struct Source(Godot.Collections.Array Arrays, Transform3D Place);

    private const float Tiny = 0.00001f;
    private const int MostParts = 18;

    private record struct Corner(Vector3 Place, Vector3 Normal, Vector3 Tangent, float Hand, Vector2 Picture, Color Paint)
    {
        public static Corner Between(in Corner one, in Corner two, float share) => new(one.Place.Lerp(two.Place, share), one.Normal.Lerp(two.Normal, share), one.Tangent.Lerp(two.Tangent, share), one.Hand, one.Picture.Lerp(two.Picture, share), one.Paint.Lerp(two.Paint, share));
    }

    private sealed class Builder
    {
        public readonly List<Vector3> Places = [], Normals = [];
        public readonly List<float> Tangents = [];
        public readonly List<Vector2> Pictures = [];
        public readonly List<Color> Paints = [];

        public void Add(in Corner corner)
        {
            Places.Add(corner.Place);
            Normals.Add(corner.Normal.LengthSquared() > Tiny ? corner.Normal.Normalized() : Vector3.Up);
            Vector3 tangent = corner.Tangent.LengthSquared() > Tiny ? corner.Tangent.Normalized() : Vector3.Right;
            Tangents.AddRange([tangent.X, tangent.Y, tangent.Z, corner.Hand]);
            Pictures.Add(corner.Picture);
            Paints.Add(corner.Paint);
        }

        public void Copy(Builder other, int index)
        {
            Places.Add(other.Places[index]);
            Normals.Add(other.Normals[index]);
            Tangents.AddRange(other.Tangents.GetRange(index * 4, 4));
            Pictures.Add(other.Pictures[index]);
            Paints.Add(other.Paints[index]);
        }
    }

    public static int CountOf(DecorInfo type)
    {
        System.Numerics.Vector3 size = type.Extent;
        float largest = MathF.Max(size.X, MathF.Max(size.Y, size.Z));
        int most = type.Kind switch
        {
            DecorMaterial.Wood => largest > 0.75f ? 9 : 7,
            DecorMaterial.Ceramic => 11,
            DecorMaterial.Glass => 9,
            DecorMaterial.Metal => 5,
            DecorMaterial.Cardboard => 6,
            _ => 7,
        };
        return largest < 0.2f ? Math.Min(most, 5) : largest < 0.45f ? Math.Min(most, 8) : most;
    }

    public static List<Shard> Cut(IReadOnlyList<Source> sources, DecorInfo type)
    {
        List<(int Surface, Corner[] Corners)> triangles = [];
        for (int i = 0; i < sources.Count; i++)
        {
            foreach (Corner[] triangle in Read(sources[i]))
            {
                triangles.Add((i, triangle));
            }
        }

        if (triangles.Count == 0)
        {
            return [];
        }

        // Boards break across the grain, so distances along the longest side count less.
        System.Numerics.Vector3 extent = type.Extent;
        Vector3 scale = Vector3.One;
        if (type.Kind == DecorMaterial.Wood)
        {
            int longest = extent.X >= extent.Y && extent.X >= extent.Z ? 0 : extent.Y >= extent.Z ? 1 : 2;
            scale[longest] = 0.5f;
        }

        Vector3[] seeds = SeedsOf(triangles, CountOf(type), scale, new Random(type.Id.Length * 7919));
        List<Shard> shards = [];
        List<Dictionary<int, Builder>> loose = [];
        float whole = 0;
        var cells = new Dictionary<int, Builder>[seeds.Length];
        var breaks = new List<(int Plane, Vector3 From, Vector3 To)>[seeds.Length];
        for (int cell = 0; cell < seeds.Length; cell++)
        {
            (cells[cell], breaks[cell]) = ([], []);
        }

        var planes = new Plane[seeds.Length, seeds.Length];
        for (int one = 0; one < seeds.Length; one++)
        {
            for (int two = 0; two < seeds.Length; two++)
            {
                if (one != two)
                {
                    // Everything below belongs to the first one.
                    Vector3 normal = (seeds[two] - seeds[one]) * scale * scale;
                    planes[one, two] = new Plane(normal.Normalized(), (seeds[one] + seeds[two]) / 2);
                }
            }
        }

        List<Corner> polygon = [], next = [];
        foreach ((int surface, Corner[] corners) in triangles)
        {
            int first = Nearest(seeds, corners[0].Place, scale), second = Nearest(seeds, corners[1].Place, scale), third = Nearest(seeds, corners[2].Place, scale);
            if (first == second && second == third)
            {
                AddFan(cells[first], surface, corners);
                continue;
            }

            for (int cell = 0; cell < seeds.Length; cell++)
            {
                polygon.Clear();
                polygon.AddRange(corners);
                for (int other = 0; other < seeds.Length && polygon.Count > 2; other++)
                {
                    if (other != cell)
                    {
                        Clip(polygon, planes[cell, other], next);
                        (polygon, next) = (next, polygon);
                    }
                }

                if (polygon.Count < 3)
                {
                    continue;
                }

                AddFan(cells[cell], surface, polygon);
                if (type.Kind == DecorMaterial.Wood)
                {
                    FindBreaks(polygon, planes, cell, breaks[cell]);
                }
            }
        }

        for (int cell = 0; cell < seeds.Length; cell++)
        {
            if (cells[cell].Count == 0)
            {
                continue;
            }

            if (breaks[cell].Count > 0)
            {
                Builder cap = new();
                Close(breaks[cell], planes, cell, cap);
                if (cap.Places.Count > 0)
                {
                    cells[cell][-1] = cap;
                }
            }

            loose.AddRange(Separate(cells[cell], type.Kind == DecorMaterial.Wood));
        }

        // Not more than the eye can follow, and nothing that is only a crumb
        foreach (Dictionary<int, Builder> part in loose.Select(part => (Part: part, Size: BoundsOf(part).Size)).Where(entry => entry.Size.Length() > 0.025f).OrderByDescending(entry => entry.Size.Length()).Take(MostParts).Select(entry => entry.Part))
        {
            Godot.Aabb bounds = BoundsOf(part);
            Vector3 middle = WeightOf(part), size = bounds.Size;
            var shape = new ArrayMesh();
            List<int> surfaces = [];
            List<Godot.Collections.Array> made = [];
            foreach ((int surface, Builder builder) in part)
            {
                made.Add(ToArrays(builder, middle));
                shape.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, made[^1]);
                surfaces.Add(surface);
            }

            RayScene.Keep(shape, index => made[index]);

            float share = Mathf.Max(size.X, 0.01f) * Mathf.Max(size.Y, 0.01f) * Mathf.Max(size.Z, 0.01f);
            whole += share;
            shards.Add(new Shard(shape, surfaces, middle, size, share, TipsOf(part.Values.SelectMany(builder => builder.Places), middle)));
        }

        return shards.ConvertAll(shard => shard with { Share = shard.Share / whole });
    }

    /// <summary>Where it would balance, if its surface is equally heavy everywhere.</summary>
    private static Vector3 WeightOf(Dictionary<int, Builder> part)
    {
        Vector3 sum = Vector3.Zero;
        float whole = 0;
        foreach (List<Vector3> places in part.Values.Select(builder => builder.Places))
        {
            for (int i = 0; i + 2 < places.Count; i += 3)
            {
                float area = (places[i + 1] - places[i]).Cross(places[i + 2] - places[i]).Length();
                sum += (places[i] + places[i + 1] + places[i + 2]) * (area / 3);
                whole += area;
            }
        }

        return whole > 0 ? sum / whole : BoundsOf(part).GetCenter();
    }

    private static Godot.Aabb BoundsOf(Dictionary<int, Builder> part)
    {
        Vector3 low = Vector3.Inf, high = -Vector3.Inf;
        foreach (Builder builder in part.Values)
        {
            foreach (Vector3 place in builder.Places)
            {
                (low, high) = (low.Min(place), high.Max(place));
            }
        }

        return new Godot.Aabb(low, high - low);
    }

    /// <summary>
    /// What does not hang together any more is a part of its own, such as the boards of a pallet. The inside and the outside of a jar
    /// do not touch either, but belong together, so whatever lies within the reach of something larger stays with it.
    /// </summary>
    private static List<Dictionary<int, Builder>> Separate(Dictionary<int, Builder> cell, bool boards)
    {
        Dictionary<Vector3I, int> known = [];
        List<int> parents = [];
        Dictionary<int, int[]> corners = [];
        foreach ((int surface, Builder builder) in cell)
        {
            int[] numbers = corners[surface] = new int[builder.Places.Count];
            for (int i = 0; i < numbers.Length; i++)
            {
                Vector3I key = (Vector3I)(builder.Places[i] * 1000).Round();
                if (!known.TryGetValue(key, out int number))
                {
                    known[key] = number = parents.Count;
                    parents.Add(number);
                }

                numbers[i] = number;
                if (i % 3 > 0)
                {
                    parents[Root(number)] = Root(numbers[i - 1]);
                }
            }
        }

        Dictionary<int, Dictionary<int, Builder>> parts = [];
        foreach ((int surface, Builder builder) in cell)
        {
            for (int i = 0; i < builder.Places.Count; i++)
            {
                int root = Root(corners[surface][i]);
                Dictionary<int, Builder> part = parts.TryGetValue(root, out Dictionary<int, Builder>? there) ? there : parts[root] = [];
                (part.TryGetValue(surface, out Builder? own) ? own : part[surface] = new Builder()).Copy(builder, i);
            }
        }

        List<(Dictionary<int, Builder> Part, Godot.Aabb Bounds)> all = [.. parts.Values.Select(part => (Part: part, Bounds: BoundsOf(part).Grow(0.003f))).OrderByDescending(entry => entry.Bounds.Volume)];
        for (int i = all.Count - 1; i > 0; i--)
        {
            for (int larger = 0; larger < i; larger++)
            {
                Godot.Aabb common = all[larger].Bounds.Intersection(all[i].Bounds);
                if (common.Volume < all[i].Bounds.Volume * (boards ? 0.6f : 0.12f))
                {
                    continue;
                }

                foreach ((int surface, Builder builder) in all[i].Part)
                {
                    Builder own = all[larger].Part.TryGetValue(surface, out Builder? there) ? there : all[larger].Part[surface] = new Builder();
                    for (int corner = 0; corner < builder.Places.Count; corner++)
                    {
                        own.Copy(builder, corner);
                    }
                }

                all[larger] = (all[larger].Part, all[larger].Bounds.Merge(all[i].Bounds));
                all.RemoveAt(i);
                break;
            }
        }

        return all.ConvertAll(entry => entry.Part);

        int Root(int index)
        {
            while (parents[index] != index)
            {
                index = parents[index] = parents[parents[index]];
            }

            return index;
        }
    }

    private static Vector3[] TipsOf(IEnumerable<Vector3> places, Vector3 middle)
    {
        List<Vector3> ways = [];
        for (int i = 0; i < 27; i++)
        {
            if (i != 13)
            {
                ways.Add(new Vector3((i % 3) - 1, (i / 3 % 3) - 1, (i / 9) - 1));
            }
        }

        var tips = new Vector3[ways.Count];
        float[] far = [.. ways.Select(_ => float.MinValue)];
        foreach (Vector3 place in places)
        {
            Vector3 here = place - middle;
            for (int i = 0; i < tips.Length; i++)
            {
                float along = here.Dot(ways[i]);
                if (along > far[i])
                {
                    (far[i], tips[i]) = (along, here);
                }
            }
        }

        return [.. tips.Distinct()];
    }

    private static int Nearest(Vector3[] seeds, Vector3 place, Vector3 scale)
    {
        int best = 0;
        float least = float.MaxValue;
        for (int i = 0; i < seeds.Length; i++)
        {
            float distance = ((seeds[i] - place) * scale).LengthSquared();
            if (distance < least)
            {
                (best, least) = (i, distance);
            }
        }

        return best;
    }

    /// <summary>Places on the surface that are far away from each other.</summary>
    private static Vector3[] SeedsOf(List<(int Surface, Corner[] Corners)> triangles, int count, Vector3 scale, Random random)
    {
        float[] areas = new float[triangles.Count];
        float sum = 0;
        for (int i = 0; i < areas.Length; i++)
        {
            Corner[] corners = triangles[i].Corners;
            areas[i] = sum += (corners[1].Place - corners[0].Place).Cross(corners[2].Place - corners[0].Place).Length();
        }

        List<Vector3> seeds = [];
        for (int i = 0; i < count; i++)
        {
            (Vector3 Place, float Distance) best = (default, -1);
            // Not simply the farthest of many, or all parts would have the same size.
            for (int attempt = 0; attempt < 5; attempt++)
            {
                int index = Array.BinarySearch(areas, (float)random.NextDouble() * sum);
                Corner[] corners = triangles[Math.Clamp(index < 0 ? ~index : index, 0, areas.Length - 1)].Corners;
                float one = (float)random.NextDouble(), two = (float)random.NextDouble() * (1 - one);
                Vector3 place = (corners[0].Place * (1 - one - two)) + (corners[1].Place * one) + (corners[2].Place * two);
                float distance = seeds.Count == 0 ? 0 : seeds.Min(seed => ((seed - place) * scale).Length());
                if (distance > best.Distance)
                {
                    best = (place, distance);
                }
            }

            if (i == 0 || best.Distance > 0.004f)
            {
                seeds.Add(best.Place);
            }
        }

        return [.. seeds];
    }

    private static void Clip(List<Corner> polygon, in Plane plane, List<Corner> result)
    {
        result.Clear();
        for (int i = 0; i < polygon.Count; i++)
        {
            Corner here = polygon[i], after = polygon[(i + 1) % polygon.Count];
            float one = plane.DistanceTo(here.Place), two = plane.DistanceTo(after.Place);
            if (one <= 0)
            {
                result.Add(here);
            }

            if ((one < 0 && two > 0) || (one > 0 && two < 0))
            {
                result.Add(Corner.Between(here, after, one / (one - two)));
            }
        }
    }

    private static void AddFan(Dictionary<int, Builder> cell, int surface, IReadOnlyList<Corner> polygon)
    {
        if (!cell.TryGetValue(surface, out Builder? builder))
        {
            cell[surface] = builder = new Builder();
        }

        for (int i = 2; i < polygon.Count; i++)
        {
            builder.Add(polygon[0]);
            builder.Add(polygon[i - 1]);
            builder.Add(polygon[i]);
        }
    }

    private static void FindBreaks(List<Corner> polygon, Plane[,] planes, int cell, List<(int Plane, Vector3 From, Vector3 To)> breaks)
    {
        for (int i = 0; i < polygon.Count; i++)
        {
            Vector3 from = polygon[i].Place, to = polygon[(i + 1) % polygon.Count].Place;
            if (from.DistanceSquaredTo(to) < Tiny * Tiny)
            {
                continue;
            }

            for (int other = 0; other < planes.GetLength(0); other++)
            {
                if (other != cell && MathF.Abs(planes[cell, other].DistanceTo(from)) < Tiny && MathF.Abs(planes[cell, other].DistanceTo(to)) < Tiny)
                {
                    breaks.Add((other, from, to));
                    break;
                }
            }
        }
    }

    /// <summary>Fills the ends of broken boards. Each board gets one of its own, even if several break at the same place.</summary>
    private static void Close(List<(int Plane, Vector3 From, Vector3 To)> breaks, Plane[,] planes, int cell, Builder cap)
    {
        foreach (IGrouping<int, (int Plane, Vector3 From, Vector3 To)> group in breaks.GroupBy(line => line.Plane))
        {
            (int Plane, Vector3 From, Vector3 To)[] lines = [.. group];
            int[] parents = [.. Enumerable.Range(0, lines.Length)];
            Dictionary<Vector3I, int> known = [];
            for (int i = 0; i < lines.Length; i++)
            {
                foreach (Vector3 end in (Vector3[])[lines[i].From, lines[i].To])
                {
                    Vector3I key = (Vector3I)(end * 1000).Round();
                    if (known.TryGetValue(key, out int other))
                    {
                        parents[Root(i)] = Root(other);
                    }

                    known[key] = i;
                }
            }

            Vector3 normal = planes[cell, group.Key].Normal;
            Vector3 aside = (MathF.Abs(normal.Y) < 0.8f ? Vector3.Up : Vector3.Right).Cross(normal).Normalized();
            foreach (IGrouping<int, (int Plane, Vector3 From, Vector3 To)> board in lines.Select((line, index) => (line, Root: Root(index))).GroupBy(entry => entry.Root, entry => entry.line))
            {
                if (board.Count() < 3)
                {
                    continue;
                }

                Vector3 middle = Vector3.Zero;
                foreach ((_, Vector3 from, Vector3 to) in board)
                {
                    middle += (from + to) / 2;
                }

                middle /= board.Count();
                foreach ((_, Vector3 from, Vector3 to) in board)
                {
                    // Seen from outside, corners go clockwise.
                    bool turned = (from - middle).Cross(to - middle).Dot(normal) > 0;
                    foreach (Vector3 place in (Vector3[])[middle, turned ? to : from, turned ? from : to])
                    {
                        cap.Add(new Corner(place, normal, aside, 1, new Vector2(place.Dot(aside), place.Dot(normal.Cross(aside))) * 4, Colors.White));
                    }
                }
            }

            int Root(int index)
            {
                while (parents[index] != index)
                {
                    index = parents[index] = parents[parents[index]];
                }

                return index;
            }
        }
    }

    private static IEnumerable<Corner[]> Read(Source source)
    {
        Godot.Collections.Array arrays = source.Arrays;
        Vector3[] places = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(), normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        float[] tangents = arrays[(int)Mesh.ArrayType.Tangent].VariantType == Variant.Type.PackedFloat32Array ? arrays[(int)Mesh.ArrayType.Tangent].AsFloat32Array() : [];
        Vector2[] pictures = arrays[(int)Mesh.ArrayType.TexUV].VariantType == Variant.Type.PackedVector2Array ? arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array() : [];
        Color[] paints = arrays[(int)Mesh.ArrayType.Color].VariantType == Variant.Type.PackedColorArray ? arrays[(int)Mesh.ArrayType.Color].AsColorArray() : [];
        int[] order = arrays[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.PackedInt32Array ? arrays[(int)Mesh.ArrayType.Index].AsInt32Array() : [];
        int count = order.Length > 0 ? order.Length : places.Length;
        for (int i = 0; i + 2 < count; i += 3)
        {
            yield return [At(i), At(i + 1), At(i + 2)];
        }

        Corner At(int number)
        {
            int index = order.Length > 0 ? order[number] : number;
            bool bent = tangents.Length >= (index * 4) + 4;
            return new Corner(
                source.Place * places[index],
                source.Place.Basis * (normals.Length > index ? normals[index] : Vector3.Up),
                source.Place.Basis * (bent ? new Vector3(tangents[index * 4], tangents[(index * 4) + 1], tangents[(index * 4) + 2]) : Vector3.Right),
                bent ? tangents[(index * 4) + 3] : 1,
                pictures.Length > index ? pictures[index] : Vector2.Zero,
                paints.Length > index ? paints[index] : Colors.White);
        }
    }

    /// <summary>The smallest possible part, to get the graphics card ready. All of them send the same about their corners.</summary>
    public static ArrayMesh CreateSample()
    {
        var builder = new Builder();
        foreach (Vector3 place in new[] { Vector3.Zero, Vector3.Right, Vector3.Up })
        {
            builder.Add(new Corner(place * 0.001f, Vector3.Back, Vector3.Right, 1, Vector2.Zero, Colors.White));
        }

        var shape = new ArrayMesh();
        shape.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, ToArrays(builder, Vector3.Zero));
        return shape;
    }

    private static Godot.Collections.Array ToArrays(Builder builder, Vector3 middle)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = builder.Places.Select(place => place - middle).ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = builder.Normals.ToArray();
        arrays[(int)Mesh.ArrayType.Tangent] = builder.Tangents.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = builder.Pictures.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = builder.Paints.ToArray();
        return arrays;
    }
}
