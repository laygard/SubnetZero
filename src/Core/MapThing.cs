using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

public enum ThingKind : byte
{
    /// <summary>A crate, a pile of sacks or something like it. Its shape is a box.</summary>
    Crate,

    /// <summary>One of <see cref="GameMap.Fixtures"/>.</summary>
    Vehicle,

    Parasol,

    /// <summary>One panel of a construction fence. It has no collision, because it stands beyond the border.</summary>
    Fence,

    /// <summary>The concrete under such a fence.</summary>
    Foot,
}

/// <summary>How a thing lies: its center of mass, and how it is turned compared to its place at home.</summary>
public readonly record struct ThingPose(Vector3 Center, Quaternion Turn);

public enum ThingWhere : byte
{
    /// <summary>Where the map has put it.</summary>
    Home,

    /// <summary>On its way. Nothing collides with it.</summary>
    Away,

    /// <summary>Somewhere else.</summary>
    Moved,
}

public readonly record struct ThingPlace(ThingWhere Where, ThingPose Pose = default);

/// <summary>
/// Something large that stands on a map as cover and that explosions push around. As long as it is at home, its collision is that of the map.
/// </summary>
/// <param name="Bounds">The space it takes at home.</param>
/// <param name="Boxes">Which of the <see cref="GameMap.Boxes"/> of the whole map belong to it.</param>
/// <param name="Fixture">Number of the vehicle, or -1.</param>
/// <param name="Details">Which of the <see cref="GameMap.Details"/> belong to it.</param>
public sealed record MapThing(ThingKind Kind, Aabb Bounds, DecorMaterial Material, IReadOnlyList<int> Boxes, int Fixture = -1, IReadOnlyList<int>? Details = null)
{
    private const int MostTips = 26;

    /// <summary>What the fence leans and is turned by at home. Its shape does not follow the axes of the map.</summary>
    public Quaternion Slant { get; init; } = Quaternion.Identity;

    /// <summary>Center of mass at home.</summary>
    public Vector3 Pivot { get; private init; }

    public TumbleShape Shape { get; private init; }

    public ThingPose Home => new(Pivot, Quaternion.Identity);

    public Vector3 Size => Bounds.Max - Bounds.Min;

    /// <summary>From a place at home to where it is in another pose.</summary>
    public Vector3 Place(in ThingPose pose, Vector3 atHome) => pose.Center + Vector3.Transform(atHome - Pivot, pose.Turn);

    /// <summary>From a place on the map to the same point of the thing at home.</summary>
    public Vector3 Back(in ThingPose pose, Vector3 place) => Pivot + Vector3.Transform(place - pose.Center, Quaternion.Conjugate(pose.Turn));

    /// <summary>With weight and shape, which follow from its kind and its collision.</summary>
    /// <param name="boxes">All of the map.</param>
    /// <param name="size">For a fence: how wide, high and thick it is itself.</param>
    public MapThing Weighed(IReadOnlyList<MapBox> boxes, Vector3? size = null)
    {
        Vector3 middle = (Bounds.Min + Bounds.Max) / 2, extent = size ?? Size;
        float volume = extent.X * extent.Y * extent.Z;
        switch (Kind)
        {
            case ThingKind.Vehicle:
            {
                Vector3 pivot = middle with { Y = Bounds.Min.Y + (Size.Y * 0.4f) };
                return this with { Pivot = pivot, Shape = new TumbleShape(extent, -1, Math.Clamp(volume * 70, 90, 1600), 0.12f, TipsOf(Boxes.Select(index => boxes[index].Bounds), pivot)) };
            }

            case ThingKind.Parasol:
            {
                // The foot is of stone, so the middle is low.
                Vector3 pivot = middle with { Y = Bounds.Min.Y + 0.55f };
                float wide = Boxes.Max(index => boxes[index].Bounds.Max.X - boxes[index].Bounds.Min.X) / 2, high = Boxes.Max(index => boxes[index].Bounds.Max.Y) - pivot.Y;
                List<Vector3> tips = [];
                for (int i = 0; i < 8; i++)
                {
                    (float sine, float cosine) = MathF.SinCos(i * MathF.PI / 4);
                    tips.Add(new Vector3(cosine * wide * 1.08f, high - 0.32f, sine * wide * 1.08f));
                }

                tips.Add(new Vector3(0, high + 0.1f, 0));
                tips.AddRange(new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) }.Select(corner => new Vector3(corner.Item1 * 0.24f, Bounds.Min.Y - pivot.Y, corner.Item2 * 0.24f)));
                return this with { Pivot = pivot, Shape = new TumbleShape(new Vector3(wide * 1.4f, 2.4f, wide * 1.4f), -1, 32, 0.15f, [.. tips]) };
            }

            case ThingKind.Foot:
                return this with { Pivot = middle, Shape = new TumbleShape(extent, -1, 28, 0.06f, [.. CornersOf(extent / 2).Select(corner => Vector3.Transform(corner, Slant))]) };
            case ThingKind.Fence:
                return this with { Pivot = middle, Shape = new TumbleShape(extent, -1, 28, 0.2f, [.. CornersOf(extent / 2).Select(corner => Vector3.Transform(corner, Slant))]) };
            default:
            {
                float dense = Material switch { DecorMaterial.Metal => 90, DecorMaterial.Plant => 120, _ => 55 };
                return this with { Pivot = middle, Shape = new TumbleShape(extent, -1, Math.Clamp(volume * dense, 25, 700), Material switch { DecorMaterial.Metal => 0.16f, DecorMaterial.Plant => 0.02f, _ => 0.14f }) };
            }
        }
    }

    private static IEnumerable<Vector3> CornersOf(Vector3 half)
    {
        for (int i = 0; i < 8; i++)
        {
            yield return new Vector3((i & 1) == 0 ? -half.X : half.X, (i & 2) == 0 ? -half.Y : half.Y, (i & 4) == 0 ? -half.Z : half.Z);
        }
    }

    /// <summary>The corners that stick out the most in any direction.</summary>
    private static Vector3[] TipsOf(IEnumerable<Aabb> parts, Vector3 pivot)
    {
        List<Vector3> corners = [.. parts.SelectMany(part => CornersOf((part.Max - part.Min) / 2).Select(corner => ((part.Min + part.Max) / 2) + corner - pivot))];
        List<Vector3> tips = [];
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                for (int z = -1; z <= 1; z++)
                {
                    if (x == 0 && y == 0 && z == 0)
                    {
                        continue;
                    }

                    // Corners on one side are equally far. A little of another direction decides, so that both sides get theirs.
                    Vector3 way = new Vector3(x, y, z) + (new Vector3(z, x, y) * 0.01f), best = corners.MaxBy(corner => Vector3.Dot(corner, way));
                    if (!tips.Exists(tip => Vector3.DistanceSquared(tip, best) < 0.01f) && tips.Count < MostTips)
                    {
                        tips.Add(best);
                    }
                }
            }
        }

        // Always the four lowest corners of the whole, or it would stand askew.
        foreach (Vector3 way in new Vector3[] { new(1, -9, 1), new(1, -9, -1), new(-1, -9, 1), new(-1, -9, -1) })
        {
            Vector3 best = corners.MaxBy(corner => Vector3.Dot(corner, way));
            if (!tips.Contains(best) && tips.Count < MostTips)
            {
                tips.Add(best);
            }
        }

        return [.. tips];
    }

    /// <summary>Its collision in a pose. What is turned becomes rows of narrow boxes, because the collision only knows straight ones.</summary>
    /// <param name="boxes">All boxes of the whole map.</param>
    public void AddBoxes(IReadOnlyList<MapBox> boxes, in ThingPose pose, List<MapBox> into)
    {
        foreach (int index in Boxes)
        {
            MapBox box = boxes[index];
            Slice(box, Place(pose, (box.Bounds.Min + box.Bounds.Max) / 2), (box.Bounds.Max - box.Bounds.Min) / 2, pose.Turn, Kind == ThingKind.Vehicle ? 0.4f : 0.25f, into);
        }
    }

    /// <summary>Less than 5 degrees count as straight.</summary>
    private const float Straight = 0.9962f;
    private const float LayerMeters = 0.3f;

    /// <summary>Parts smaller than this stay a single box, however they are turned.</summary>
    private const float SmallMeters = 0.55f;

    /// <summary>A bullet meets several of the narrow boxes, so the metal of each one counts less.</summary>
    private const float SliceShell = 0.6f;

    private static void Slice(MapBox box, Vector3 center, Vector3 half, Quaternion turn, float width, List<MapBox> into)
    {
        Quaternion back = Quaternion.Conjugate(turn);
        Span<Vector3> axes = [Vector3.Transform(Vector3.UnitX, turn), Vector3.Transform(Vector3.UnitY, turn), Vector3.Transform(Vector3.UnitZ, turn)];
        Vector3 reach = (Vector3.Abs(axes[0]) * half.X) + (Vector3.Abs(axes[1]) * half.Y) + (Vector3.Abs(axes[2]) * half.Z), straight = Vector3.Zero;
        int level = -1, even = 0;
        for (int i = 0; i < 3; i++)
        {
            Vector3 along = Vector3.Abs(axes[i]);
            int main = along.X > along.Y && along.X > along.Z ? 0 : along.Y > along.Z ? 1 : 2;
            even += along[main] > Straight ? 1 : 0;
            straight[main] = half[i];
            level = along.Y > Straight ? i : level;
        }

        if (even == 3 || MathF.Max(reach.X, reach.Z) < SmallMeters / 2)
        {
            Vector3 extent = even == 3 ? straight : reach * 0.85f;
            into.Add(box with { Bounds = new Aabb(center - extent, center + extent) });
            return;
        }

        // Rows along its longer side, each one as deep as the thing is in the middle of the row.
        int row = reach.X >= reach.Z ? 0 : 2, deep = 2 - row;
        int rows = Math.Max(2, (int)MathF.Ceiling(2 * reach[row] / width)), layers = level >= 0 ? 1 : Math.Max(2, (int)MathF.Ceiling(2 * reach.Y / LayerMeters));
        float high = level >= 0 ? half[level] : reach.Y, wide = 2 * reach[row] / rows, tall = 2 * high / layers;
        Vector3 way = Vector3.Zero;
        way[deep] = 1;
        way = Vector3.Transform(way, back);
        for (int layer = 0; layer < layers; layer++)
        {
            for (int i = 0; i < rows; i++)
            {
                Vector3 middle = Vector3.Zero;
                middle[row] = -reach[row] + ((i + 0.5f) * wide);
                middle.Y = -high + ((layer + 0.5f) * tall);
                Vector3 start = Vector3.Transform(middle, back);
                float near = float.MinValue, far = float.MaxValue;
                for (int axis = 0; axis < 3; axis++)
                {
                    if (level >= 0 && axis == level)
                    {
                        continue;
                    }

                    if (MathF.Abs(way[axis]) < 1e-5f)
                    {
                        far = MathF.Abs(start[axis]) > half[axis] ? float.MinValue : far;
                        continue;
                    }

                    float one = (-half[axis] - start[axis]) / way[axis], two = (half[axis] - start[axis]) / way[axis];
                    (near, far) = (MathF.Max(near, MathF.Min(one, two)), MathF.Min(far, MathF.Max(one, two)));
                }

                if (far - near < 0.03f)
                {
                    continue;
                }

                Vector3 low = center + middle, top = low;
                (low[row], top[row]) = (low[row] - (wide / 2), top[row] + (wide / 2));
                (low.Y, top.Y) = (low.Y - (tall / 2), top.Y + (tall / 2));
                (low[deep], top[deep]) = (center[deep] + near, center[deep] + far);
                into.Add(box with { Bounds = new Aabb(low, top), ShellShare = SliceShell });
            }
        }
    }
}
