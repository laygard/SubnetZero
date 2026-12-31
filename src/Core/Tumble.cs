using System;
using System.Collections.Generic;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>What a thing is like when it falls and rolls.</summary>
/// <param name="Size">Wide, high and deep in meters.</param>
/// <param name="Round">The axis it is round about: 0, 1 or 2, or -1 for a box.</param>
/// <param name="Bounce">Share of the speed that is left after it has hit the ground.</param>
public readonly record struct TumbleShape(Vector3 Size, int Round, float Kilos, float Bounce)
{
    /// <summary>What turns it about the axes of its model, one divided by the moment of inertia.</summary>
    public Vector3 EaseOfTurning
    {
        get
        {
            Vector3 square = Size * Size;
            var moment = new Vector3(square.Y + square.Z, square.X + square.Z, square.X + square.Y) * (Kilos / 12);
            if (Round >= 0)
            {
                float wide = Size[(Round + 1) % 3] / 2, along = Size[Round];
                float across = Kilos * ((3 * wide * wide) + (along * along)) / 12;
                moment = new Vector3(across);
                moment[Round] = Kilos * wide * wide / 2;
            }

            return Vector3.One / Vector3.Max(moment, new Vector3(1e-5f));
        }
    }

    /// <summary>How far it reaches from its middle in one direction of the map.</summary>
    public float ReachOf(Quaternion turn, Vector3 way)
    {
        Vector3 local = Vector3.Transform(way, Quaternion.Conjugate(turn)), half = Size / 2;
        if (Round < 0)
        {
            return Vector3.Dot(Vector3.Abs(local), half);
        }

        float along = local[Round];
        return (MathF.Abs(along) * half[Round]) + (MathF.Sqrt(MathF.Max(0, 1 - (along * along))) * half[(Round + 1) % 3]);
    }
}

/// <summary>Something solid that does not move while a thing falls.</summary>
/// <param name="Piece">Number of the loose thing, or -1 for a part of the map.</param>
public readonly record struct TumbleObstacle(Vector3 Center, Vector3 Half, Quaternion Turn, int Piece = -1)
{
    public static TumbleObstacle Of(in Aabb bounds) => new((bounds.Min + bounds.Max) / 2, (bounds.Max - bounds.Min) / 2, Quaternion.Identity);
}

/// <summary>One moment at which something has hit the ground or a wall.</summary>
/// <param name="Speed">Towards the surface, in meters per second.</param>
public readonly record struct TumbleImpact(float Seconds, float Speed, Vector3 Place);

/// <summary>Everything that happens to a thing from a push until it lies still.</summary>
public sealed class TumblePath
{
    internal const float PoseSeconds = 0.02f;

    internal List<(Vector3 Center, Quaternion Turn)> Poses { get; } = [];
    internal List<TumbleImpact> Hits { get; } = [];

    public IReadOnlyList<TumbleImpact> Impacts => Hits;

    public float Seconds => (Poses.Count - 1) * PoseSeconds;

    public (Vector3 Center, Quaternion Turn) End => Poses[^1];

    /// <summary>The loose thing on which it has come to rest, or -1.</summary>
    public int RestsOn { get; internal set; } = -1;

    /// <summary>It fell out of the map.</summary>
    public bool IsLost { get; internal set; }

    /// <summary>It ended on the water.</summary>
    public bool IsAfloat { get; internal set; }

    /// <summary>Longest way of its middle from the start.</summary>
    public float Farthest { get; internal set; }

    public (Vector3 Center, Quaternion Turn) At(float seconds)
    {
        float at = Math.Clamp(seconds / PoseSeconds, 0, Poses.Count - 1);
        int first = Math.Min((int)at, Poses.Count - 1), next = Math.Min(first + 1, Poses.Count - 1);
        return (Vector3.Lerp(Poses[first].Center, Poses[next].Center, at - first), Quaternion.Slerp(Poses[first].Turn, Poses[next].Turn, at - first));
    }

    public Vector3 VelocityAt(float seconds) => seconds >= Seconds ? Vector3.Zero : (At(seconds + PoseSeconds).Center - At(seconds).Center) / PoseSeconds;

    public Vector3 SpinAt(float seconds)
    {
        if (seconds >= Seconds)
        {
            return Vector3.Zero;
        }

        Quaternion change = At(seconds + PoseSeconds).Turn * Quaternion.Conjugate(At(seconds).Turn);
        change = change.W < 0 ? -change : change;
        return new Vector3(change.X, change.Y, change.Z) * (2 / PoseSeconds);
    }
}

/// <summary>
/// Lets a single thing fall, topple, slide and roll until it lies still. All of it is calculated at once, without the engine, because the
/// server runs without it. The same push gives nearly the same way on every computer, and the server tells everybody where it ends.
/// </summary>
public static class Tumble
{
    public const float Gravity = 9.8f;
    private const float Step = TumblePath.PoseSeconds / 2;
    private const int MostSteps = 600;

    /// <summary>After so many seconds everything gets slower, so that nothing rolls for long.</summary>
    private const float TiredSeconds = 2.2f;
    private const float Friction = 0.55f;

    /// <summary>Slower than this it does not bounce any more.</summary>
    private const float LeastBounce = 0.7f;
    private const float StillSpeed = 0.07f, StillSpin = 0.22f;
    private const int StillSteps = 16;

    /// <summary>So deep things may be in the ground, or they would tremble.</summary>
    private const float Slack = 0.002f;
    private const float LostMeters = 6;
    private const float LeastImpact = 0.9f;
    private const float ImpactPause = 0.09f;

    /// <summary>So long something drifts on the water before the water alone moves it.</summary>
    private const float AfloatSeconds = 0.7f;
    private const int MostContacts = 24;
    private const float SearchStep = 0.4f;

    private struct Contact
    {
        public Vector3 Arm, Normal, Side;
        public float Depth, Bounce, Pressed, Dragged;
        public int Piece;
    }

    /// <param name="water">Height of the surface at a place, or negative infinity.</param>
    /// <param name="floats">Share of its height that is below the surface when it floats, or 0.</param>
    public static TumblePath Run(in TumbleShape shape, Vector3 center, Quaternion turn, Vector3 velocity, Vector3 spin, IReadOnlyList<TumbleObstacle> solid, Func<Vector3, float>? water = null, float floats = 0)
    {
        var path = new TumblePath();
        path.Poses.Add((center, turn));
        Vector3 start = center, ease = shape.EaseOfTurning;
        float light = 1 / shape.Kilos, radius = shape.Size.Length() / 2, lowest = float.MaxValue;
        foreach (TumbleObstacle obstacle in solid)
        {
            lowest = MathF.Min(lowest, obstacle.Center.Y - obstacle.Half.Length());
        }

        lowest = MathF.Min(lowest, center.Y) - LostMeters;
        Vector3[] outline = OutlineOf(shape);
        Span<Vector3> points = stackalloc Vector3[outline.Length + 12];
        Span<Contact> contacts = stackalloc Contact[MostContacts];
        // Only what is close, looked up again whenever it has moved a bit.
        List<TumbleObstacle> near = new(16);
        var searched = new Vector3(float.PositiveInfinity);
        int still = 0;
        float lastImpact = -1, wet = 0;
        for (int step = 1; step <= MostSteps; step++)
        {
            float seconds = step * Step;
            velocity.Y -= Gravity * Step;
            float level = water?.Invoke(center) ?? float.NegativeInfinity;
            float under = Math.Clamp((level - center.Y + (shape.ReachOf(turn, Vector3.UnitY))) / MathF.Max(0.05f, 2 * shape.ReachOf(turn, Vector3.UnitY)), 0, 1);
            if (under > 0)
            {
                // Something heavy still falls through water, only slower.
                velocity.Y += Gravity * Step * (floats > 0 ? MathF.Min(under / floats, 2.5f) : 0.35f * under);
                velocity *= 1 - (3.5f * under * Step);
                spin *= 1 - (3 * under * Step);
                wet += floats > 0 && under > floats * 0.5f ? Step : 0;
                if (wet > AfloatSeconds)
                {
                    path.IsAfloat = true;
                    break;
                }
            }

            if (!(Vector3.DistanceSquared(searched, center) < SearchStep * SearchStep))
            {
                searched = center;
                near.Clear();
                float reach = radius + (SearchStep * 1.5f);
                foreach (TumbleObstacle obstacle in solid)
                {
                    Vector3 way = center - obstacle.Center;
                    Vector3 local = Vector3.Abs(obstacle.Turn.IsIdentity ? way : Vector3.Transform(way, Quaternion.Conjugate(obstacle.Turn)));
                    if (Vector3.Max(local - obstacle.Half, Vector3.Zero).LengthSquared() < reach * reach)
                    {
                        near.Add(obstacle);
                    }
                }
            }

            int count = 0;
            int corners = Corners(shape, outline, turn, points);
            foreach (TumbleObstacle obstacle in near)
            {
                Vector3 way = center - obstacle.Center;
                bool straight = obstacle.Turn.IsIdentity;
                Quaternion back = straight ? Quaternion.Identity : Quaternion.Conjugate(obstacle.Turn);
                Vector3 local = straight ? way : Vector3.Transform(way, back);
                Vector3 outside = Vector3.Max(Vector3.Abs(local) - obstacle.Half, Vector3.Zero);
                if (outside.LengthSquared() > radius * radius * 1.02f)
                {
                    continue;
                }

                for (int i = 0; i < corners && count < MostContacts; i++)
                {
                    Vector3 place = straight ? way + points[i] : Vector3.Transform(way + points[i], back);
                    Vector3 depth = obstacle.Half - Vector3.Abs(place);
                    if (depth.X <= 0 || depth.Y <= 0 || depth.Z <= 0)
                    {
                        continue;
                    }

                    // The side it came through. A fast corner can be closer to another one already.
                    Vector3 speed = velocity + Vector3.Cross(spin, points[i]);
                    Vector3 moved = (straight ? speed : Vector3.Transform(speed, back)) * (Step * 1.5f);
                    int axis = -1;
                    float best = float.MaxValue;
                    for (int j = 0; j < 3; j++)
                    {
                        bool came = depth[j] - MathF.Max(0, -moved[j] * MathF.Sign(place[j])) <= Slack;
                        float rank = depth[j] + (came ? 0 : 1) + (outside[j] > 0 ? 0 : 0.5f);
                        if (rank < best)
                        {
                            (best, axis) = (rank, j);
                        }
                    }

                    Vector3 normal = Vector3.Zero;
                    normal[axis] = MathF.Sign(place[axis]) < 0 ? -1 : 1;
                    normal = straight ? normal : Vector3.Transform(normal, obstacle.Turn);
                    float towards = Vector3.Dot(speed, normal);
                    Vector3 along = speed - (normal * towards);
                    contacts[count++] = new Contact
                    {
                        Arm = points[i], Normal = normal, Depth = depth[axis], Piece = obstacle.Piece,
                        Side = along.LengthSquared() > 1e-8f ? Vector3.Normalize(along) : Vector3.Zero,
                        Bounce = towards < -LeastBounce ? -towards * shape.Bounce : 0,
                    };
                    if (towards < -LeastImpact && seconds - lastImpact > ImpactPause)
                    {
                        lastImpact = seconds;
                        path.Hits.Add(new TumbleImpact(seconds, -towards, center + points[i]));
                    }
                }
            }

            for (int round = 0; round < 6 && count > 0; round++)
            {
                for (int i = 0; i < count; i++)
                {
                    ref Contact contact = ref contacts[i];
                    float needed = (contact.Bounce - Vector3.Dot(velocity + Vector3.Cross(spin, contact.Arm), contact.Normal)) / Give(contact.Arm, contact.Normal);
                    float before = contact.Pressed;
                    contact.Pressed = MathF.Max(0, before + needed);
                    Hit(contact.Arm, contact.Normal * (contact.Pressed - before));
                    if (contact.Side != Vector3.Zero)
                    {
                        float drag = -Vector3.Dot(velocity + Vector3.Cross(spin, contact.Arm), contact.Side) / Give(contact.Arm, contact.Side);
                        float held = contact.Dragged, most = contact.Pressed * Friction;
                        contact.Dragged = Math.Clamp(held + drag, -most, most);
                        Hit(contact.Arm, contact.Side * (contact.Dragged - held));
                    }
                }
            }

            // Out of the ground, only as far as the deepest corner.
            Vector3 lift = Vector3.Zero;
            for (int i = 0; i < count; i++)
            {
                float missing = contacts[i].Depth - Slack - Vector3.Dot(lift, contacts[i].Normal);
                lift += missing > 0 ? contacts[i].Normal * missing : Vector3.Zero;
            }

            Vector3 next = center + (velocity * Step) + (lift * 0.4f);
            KeepOutside(near, center, ref next, ref velocity);
            center = next;
            float tired = MathF.Max(0, seconds - TiredSeconds);
            velocity *= 1 - (Step * (0.05f + (count > 0 ? tired * 1.5f : 0)));
            spin *= 1 - (Step * (count > 0 ? 0.9f + (tired * 1.5f) : 0.15f));
            turn = Quaternion.Normalize(turn + (new Quaternion(spin * (Step / 2), 0) * turn));
            path.Farthest = MathF.Max(path.Farthest, Vector3.Distance(center, start));
            if (step % 2 == 0)
            {
                path.Poses.Add((center, turn));
            }

            if (center.Y < lowest)
            {
                path.IsLost = true;
                break;
            }

            still = count > 0 && velocity.LengthSquared() < StillSpeed * StillSpeed && spin.LengthSquared() < StillSpin * StillSpin ? still + 1 : 0;
            if (still >= StillSteps || step == MostSteps)
            {
                float strongest = 0;
                for (int i = 0; i < count; i++)
                {
                    if (contacts[i].Normal.Y > 0.7f && contacts[i].Pressed > strongest)
                    {
                        (strongest, path.RestsOn) = (contacts[i].Pressed, contacts[i].Piece);
                    }
                }

                break;
            }
        }

        return path;

        float Give(Vector3 arm, Vector3 way)
        {
            Vector3 lever = Vector3.Cross(arm, way);
            return light + Vector3.Dot(lever, Ease(lever));
        }

        void Hit(Vector3 arm, Vector3 push)
        {
            velocity += push * light;
            spin += Ease(Vector3.Cross(arm, push));
        }

        Vector3 Ease(Vector3 twist) => Vector3.Transform(Vector3.Transform(twist, Quaternion.Conjugate(turn)) * ease, turn);
    }

    /// <summary>However hard it is squeezed, the middle of a thing never enters a part of the map.</summary>
    private static void KeepOutside(List<TumbleObstacle> solid, Vector3 center, ref Vector3 next, ref Vector3 velocity)
    {
        const float gap = 0.01f;
        foreach (TumbleObstacle obstacle in solid)
        {
            if (!obstacle.Turn.IsIdentity)
            {
                continue;
            }

            Vector3 depth = obstacle.Half + new Vector3(gap) - Vector3.Abs(next - obstacle.Center);
            if (depth.X <= 0 || depth.Y <= 0 || depth.Z <= 0)
            {
                continue;
            }

            Vector3 before = Vector3.Abs(center - obstacle.Center) - obstacle.Half;
            int axis = before.X >= before.Y && before.X >= before.Z ? 0 : before.Y >= before.Z ? 1 : 2;
            float side = center[axis] < obstacle.Center[axis] ? -1 : 1;
            next[axis] = obstacle.Center[axis] + (side * (obstacle.Half[axis] + gap));
            velocity[axis] = side * MathF.Max(0, velocity[axis] * side);
        }
    }

    /// <summary>What a push at one point does: the change of its speed and of its spin.</summary>
    public static (Vector3 Velocity, Vector3 Spin) Push(in TumbleShape shape, Quaternion turn, Vector3 arm, Vector3 push) =>
        (push / shape.Kilos, Vector3.Transform(Vector3.Transform(Vector3.Cross(arm, push), Quaternion.Conjugate(turn)) * shape.EaseOfTurning, turn));

    /// <summary>Points of a box that can touch something: the corners and, if it is large, some between them.</summary>
    private static Vector3[] OutlineOf(in TumbleShape shape)
    {
        if (shape.Round >= 0)
        {
            return [];
        }

        Vector3 half = shape.Size / 2;
        List<Vector3> points = [];
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                for (int z = -1; z <= 1; z++)
                {
                    if ((x != 0 || half.X > 0.3f) && (y != 0 || half.Y > 0.3f) && (z != 0 || half.Z > 0.3f) && (x != 0 || y != 0 || z != 0))
                    {
                        points.Add(new Vector3(x, y, z) * half);
                    }
                }
            }
        }

        return [.. points];
    }

    /// <summary>
    /// The points at this moment, seen from the middle. Something round touches with those points of its two rims that are farthest in the
    /// directions of the map, so it rolls smoothly on everything that is flat.
    /// </summary>
    private static int Corners(in TumbleShape shape, Vector3[] outline, Quaternion turn, Span<Vector3> points)
    {
        if (shape.Round < 0)
        {
            for (int i = 0; i < outline.Length; i++)
            {
                points[i] = Vector3.Transform(outline[i], turn);
            }

            return outline.Length;
        }

        Vector3 unit = Vector3.Zero;
        unit[shape.Round] = 1;
        Vector3 axis = Vector3.Transform(unit, turn);
        float half = shape.Size[shape.Round] / 2, wide = shape.Size[(shape.Round + 1) % 3] / 2;
        int count = 0;
        for (int i = 0; i < 3; i++)
        {
            Vector3 way = Vector3.Zero;
            way[i] = 1;
            Vector3 rim = way - (axis * axis[i]);
            float length = rim.Length();
            if (length < 0.02f)
            {
                // It stands upright on this side, and the points of the other two directions are its rim.
                continue;
            }

            rim *= wide / length;
            points[count++] = (axis * half) + rim;
            points[count++] = (axis * half) - rim;
            points[count++] = (axis * -half) + rim;
            points[count++] = (axis * -half) - rim;
        }

        return count;
    }
}
