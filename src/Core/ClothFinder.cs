using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

public enum ClothKind
{
    /// <summary>Held at its upper edge: laundry, table cloths, the lower edge of an awning.</summary>
    Hanging,

    /// <summary>Spread out above the ground and held all around: awnings and roofs of market stalls.</summary>
    Spread,

    /// <summary>Round and held in the middle.</summary>
    Parasol,
}

/// <param name="Way">Hanging cloth swings in this direction, level and with a length of 1.</param>
/// <param name="OneWay">Something is right behind it, such as a table, so it only moves away from there.</param>
public sealed record ClothSheet(ClothKind Kind, Vector3 Min, Vector3 Max, Vector3 Way, bool OneWay)
{
    public Vector3 Size => Max - Min;
}

/// <summary>What the shader has to know about one corner.</summary>
/// <param name="Wind">Largest way in the wind in meters. Negative if it may only move in one direction.</param>
/// <param name="Blast">The same for an explosion right beside it, never negative.</param>
/// <param name="Hold">For hanging cloth its way with a length of <see cref="ClothFinder.HangingMark"/>, for parasols the way from the pole, otherwise 0.</param>
public readonly record struct ClothCorner(float Wind, float Blast, Vector2 Hold);

/// <summary>
/// Finds everything in the cloth of a map model that can move in the wind, and where it is held. The same material is used for ropes,
/// sacks, covered crates and dark openings, which have to stay where they are. So nobody has to list the cloth of a map by hand.
/// </summary>
public static class ClothFinder
{
    public const float HangingMark = 10;
    private const float Weld = 0.003f;
    private const float SmallestArea = 0.3f;

    /// <summary>Fewer triangles are only a flat picture, such as a curtain behind a window.</summary>
    private const int FewestTriangles = 20;

    /// <param name="corners">One entry for every point. Those that stay where they are have only zeros.</param>
    public static List<ClothSheet> Find(Vector3[] points, Vector3[] normals, int[] order, out ClothCorner[] corners)
    {
        corners = new ClothCorner[points.Length];
        List<ClothSheet> result = [];
        int[] places = Places(points);
        foreach (List<int> triangles in Islands(places, order))
        {
            if (triangles.Count >= FewestTriangles && Describe(points, normals, order, triangles) is ClothSheet sheet)
            {
                result.Add(sheet);
                Hold(sheet, points, places, order, triangles, corners);
            }
        }

        return result;
    }

    /// <summary>Points at the same place get the same number.</summary>
    internal static int[] Places(Vector3[] points)
    {
        Dictionary<(int, int, int), int> known = [];
        var result = new int[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 cell = points[i] / Weld;
            var key = ((int)MathF.Round(cell.X), (int)MathF.Round(cell.Y), (int)MathF.Round(cell.Z));
            if (!known.TryGetValue(key, out int place))
            {
                known[key] = place = known.Count;
            }

            result[i] = place;
        }

        return result;
    }

    /// <summary>Triangles that hang together, by the index of their first corner.</summary>
    internal static IEnumerable<List<int>> Islands(int[] places, int[] order)
    {
        int[] parents = [.. Enumerable.Range(0, places.Length)];
        for (int i = 0; i + 2 < order.Length; i += 3)
        {
            int first = Root(places[order[i]]);
            parents[Root(places[order[i + 1]])] = first;
            parents[Root(places[order[i + 2]])] = first;
        }

        Dictionary<int, List<int>> islands = [];
        for (int i = 0; i + 2 < order.Length; i += 3)
        {
            int root = Root(places[order[i]]);
            if (!islands.TryGetValue(root, out List<int>? triangles))
            {
                islands[root] = triangles = [];
            }

            triangles.Add(i);
        }

        return islands.Values;

        int Root(int place)
        {
            while (parents[place] != place)
            {
                place = parents[place] = parents[parents[place]];
            }

            return place;
        }
    }

    private static ClothSheet? Describe(Vector3[] points, Vector3[] normals, int[] order, List<int> triangles)
    {
        Vector3 min = new(float.MaxValue), max = new(float.MinValue), facing = Vector3.Zero;
        float area = 0, level = 0;
        foreach (int i in triangles)
        {
            (Vector3 a, Vector3 b, Vector3 c) = (points[order[i]], points[order[i + 1]], points[order[i + 2]]);
            min = Vector3.Min(min, Vector3.Min(a, Vector3.Min(b, c)));
            max = Vector3.Max(max, Vector3.Max(a, Vector3.Max(b, c)));
            Vector3 cross = Vector3.Cross(b - a, c - a) / 2;
            float size = cross.Length();
            // The order of the corners says nothing, cloth is seen from both sides. The normals of a sheet all look to the same one.
            Vector3 side = normals[order[i]] + normals[order[i + 1]] + normals[order[i + 2]];
            facing += Vector3.Dot(cross, side) < 0 ? -cross : cross;
            area += size;
            level += Math.Abs(cross.Y);
        }

        Vector3 whole = max - min;
        if (area < SmallestArea || facing.Length() < area * 0.7f)
        {
            // Small things, and whatever is closed all around
            return null;
        }

        level /= area;
        if (level < 0.45f && whole.Y is > 0.18f and < 2.5f)
        {
            Vector3 way = facing with { Y = 0 };
            if (way.Length() < area * 0.6f)
            {
                return null;
            }

            way = Vector3.Normalize(way);
            float deep = (Math.Abs(way.X) * whole.X) + (Math.Abs(way.Z) * whole.Z), wide = (Math.Abs(way.X) * whole.Z) + (Math.Abs(way.Z) * whole.X);
            // Laundry is narrow and hangs on a line. Everything wide hangs from a table or from the front of an awning.
            return deep < 0.35f ? new ClothSheet(ClothKind.Hanging, min, max, way, wide > 1.2f) : null;
        }

        if (level < 0.6f || whole.Y is < 0.12f or > 1.2f || area < 1.5f)
        {
            // Carpets are flat
            return null;
        }

        Vector3 middle = (min + max) / 2;
        float reach = triangles.SelectMany(i => new[] { order[i], order[i + 1], order[i + 2] }).Max(corner => Level(points[corner] - middle).Length());
        bool isRound = Math.Abs(whole.X - whole.Z) < whole.X * 0.06f && reach < whole.X * 0.56f;
        return new ClothSheet(isRound ? ClothKind.Parasol : ClothKind.Spread, min, max, Vector3.Zero, false);
    }

    private static void Hold(ClothSheet sheet, Vector3[] points, int[] places, int[] order, List<int> triangles, ClothCorner[] corners)
    {
        int[] own = [.. triangles.SelectMany(i => new[] { order[i], order[i + 1], order[i + 2] }).Distinct()];
        switch (sheet.Kind)
        {
            case ClothKind.Hanging:
                // The line sags, so both ends can have another height.
                Vector3 along = new(-sheet.Way.Z, 0, sheet.Way.X);
                float start = own.Min(i => Vector3.Dot(points[i], along)), length = Math.Max(0.01f, own.Max(i => Vector3.Dot(points[i], along)) - start);
                float first = TopAt(0), last = TopAt(1);
                float height = Math.Max(0.1f, Math.Max(first, last) - sheet.Min.Y);
                float wind = sheet.OneWay ? -Math.Min(0.05f, height * 0.1f) : height * 0.2f;
                float blast = sheet.OneWay ? height * 0.3f : height * 0.62f;
                foreach (int i in own)
                {
                    float top = first + ((last - first) * ShareOf(i));
                    float loose = Math.Clamp((top - points[i].Y - 0.015f) / height, 0, 1);
                    corners[i] = new ClothCorner(wind * loose, blast * loose, new Vector2(sheet.Way.X, sheet.Way.Z) * HangingMark);
                }

                float ShareOf(int i) => (Vector3.Dot(points[i], along) - start) / length;
                float TopAt(float end) => own.Where(i => Math.Abs(ShareOf(i) - end) < 0.2f).Max(i => points[i].Y);
                break;

            case ClothKind.Spread:
                List<(Vector2 A, Vector2 B)> edges = Edges(points, places, order, triangles);
                float narrow = Math.Min(sheet.Size.X, sheet.Size.Z);
                foreach (int i in own)
                {
                    float share = Math.Clamp(edges.Min(edge => Distance(Level(points[i]), edge.A, edge.B)) / (narrow * 0.45f), 0, 1);
                    float loose = share * (2 - share);
                    corners[i] = new ClothCorner(Math.Min(0.09f, narrow * 0.03f) * loose, Math.Min(0.5f, narrow * 0.14f) * loose, Vector2.Zero);
                }

                break;

            default:
                Vector2 pole = Level((sheet.Min + sheet.Max) / 2);
                float radius = Math.Max(sheet.Size.X, sheet.Size.Z) / 2;
                foreach (int i in own)
                {
                    Vector2 way = Level(points[i]) - pole;
                    float share = Math.Min(1, way.Length() / radius);
                    corners[i] = new ClothCorner(0.03f * share * share, 0.3f * share, way);
                }

                break;
        }
    }

    /// <summary>The border of a sheet, seen from above: every edge that belongs to one triangle only.</summary>
    private static List<(Vector2 A, Vector2 B)> Edges(Vector3[] points, int[] places, int[] order, List<int> triangles)
    {
        Dictionary<(int, int), (int Count, int A, int B)> known = [];
        foreach (int i in triangles)
        {
            for (int k = 0; k < 3; k++)
            {
                (int a, int b) = (order[i + k], order[i + ((k + 1) % 3)]);
                (int, int) key = places[a] < places[b] ? (places[a], places[b]) : (places[b], places[a]);
                known[key] = (known.GetValueOrDefault(key).Count + 1, a, b);
            }
        }

        return [.. known.Values.Where(edge => edge.Count == 1).Select(edge => (Level(points[edge.A]), Level(points[edge.B])))];
    }

    private static float Distance(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 way = b - a;
        float share = way.LengthSquared() < 1e-9f ? 0 : Math.Clamp(Vector2.Dot(point - a, way) / way.LengthSquared(), 0, 1);
        return Vector2.Distance(point, a + (way * share));
    }

    private static Vector2 Level(Vector3 point) => new(point.X, point.Z);
}
