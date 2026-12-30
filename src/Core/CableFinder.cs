using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

/// <param name="Way">It swings to this side, level and with a length of 1.</param>
/// <param name="Sag">How far it hangs through at most, in meters.</param>
public sealed record Cable(Vector3 Min, Vector3 Max, Vector3 Way, float Sag)
{
    /// <summary>The first corner of each of its triangles in the order.</summary>
    public required IReadOnlyList<int> Triangles { get; init; }
}

/// <summary>
/// Finds the cables in the metal of a map model: thin, long, and hanging through between the places that hold them. Handrails and pipes
/// are just as thin, but straight. Only what hangs through can swing, and it swings around the straight line between its ends.
/// </summary>
public static class CableFinder
{
    private const float LeastLength = 2, LeastSag = 0.08f;

    /// <summary>Two cables often hang from the same hook, one a bit lower. They swing together.</summary>
    private const float Thickest = 0.14f;

    /// <summary>The corners around one place of a cable are closer together than this along its way.</summary>
    private const float Gap = 0.03f;

    /// <summary>A bend upwards. Between two holds a cable only bends the other way.</summary>
    private const float Kink = 0.03f;

    /// <param name="sags">For every point how far below the straight line between its holds it hangs. 0 for everything else.</param>
    public static List<Cable> Find(Vector3[] points, int[] order, out float[] sags)
    {
        sags = new float[points.Length];
        List<Cable> result = [];
        foreach (List<int> triangles in ClothFinder.Islands(ClothFinder.Places(points), order))
        {
            if (triangles.Count < 12)
            {
                continue;
            }

            int[] own = [.. triangles.SelectMany(i => new[] { order[i], order[i + 1], order[i + 2] }).Distinct()];
            Vector3 min = new(float.MaxValue), max = new(float.MinValue);
            foreach (int i in own)
            {
                (min, max) = (Vector3.Min(min, points[i]), Vector3.Max(max, points[i]));
            }

            if (new Vector2(max.X - min.X, max.Z - min.Z).Length() >= LeastLength && max.Y - min.Y >= LeastSag && Measure(points, own, sags) is (Vector3 way, float sag))
            {
                result.Add(new Cable(min, max, way, sag) { Triangles = triangles });
            }
        }

        return result;
    }

    private static (Vector3 Way, float Sag)? Measure(Vector3[] points, int[] own, float[] sags)
    {
        // Its two ends are the two corners that are furthest apart.
        Vector3 end = own.Select(i => points[i]).MaxBy(point => Level(point - points[own[0]]));
        Vector3 start = own.Select(i => points[i]).MaxBy(point => Level(point - end));
        Vector3 along = Vector3.Normalize((end - start) with { Y = 0 });
        List<List<int>> rings = [];
        float last = float.MinValue;
        foreach (int i in own.OrderBy(i => Vector3.Dot(points[i] - start, along)))
        {
            float here = Vector3.Dot(points[i] - start, along);
            if (here - last > Gap)
            {
                rings.Add([]);
            }

            rings[^1].Add(i);
            last = here;
        }

        if (rings.Count < 5 || rings.Any(ring => Thickness(ring) > Thickest))
        {
            return null;
        }

        Vector3[] middles = [.. rings.Select(ring => ring.Aggregate(Vector3.Zero, (sum, i) => sum + points[i]) / ring.Count)];
        List<int> holds = [0];
        for (int i = 1; i < middles.Length - 1; i++)
        {
            if (Slope(i) < Slope(i - 1) - Kink)
            {
                holds.Add(i);
            }
        }

        holds.Add(middles.Length - 1);
        if (holds.Count > 2 + (middles.Length / 4))
        {
            return null;
        }

        var depths = new float[middles.Length];
        foreach ((int from, int to) in holds.Zip(holds.Skip(1)))
        {
            for (int i = from + 1; i < to; i++)
            {
                float share = Level(middles[i] - middles[from]) / Level(middles[to] - middles[from]);
                depths[i] = Math.Max(0, middles[from].Y + ((middles[to].Y - middles[from].Y) * share) - middles[i].Y);
            }
        }

        if (depths.Max() < LeastSag)
        {
            return null;
        }

        for (int i = 0; i < rings.Count; i++)
        {
            rings[i].ForEach(corner => sags[corner] = depths[i]);
        }

        return (new Vector3(-along.Z, 0, along.X), depths.Max());

        float Slope(int i) => (middles[i + 1].Y - middles[i].Y) / Math.Max(Level(middles[i + 1] - middles[i]), 0.001f);

        float Thickness(List<int> ring)
        {
            Vector3 min = new(float.MaxValue), max = new(float.MinValue);
            foreach (int i in ring)
            {
                (min, max) = (Vector3.Min(min, points[i]), Vector3.Max(max, points[i]));
            }

            return (max - min).Length();
        }
    }

    private static float Level(Vector3 way) => new Vector2(way.X, way.Z).Length();
}
