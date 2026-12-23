using System;
using System.Numerics;

namespace SubnetZero.Core;

public enum FallStyle : byte
{
    /// <summary>To the knees and on the face.</summary>
    Forward,
    Backward,

    /// <summary>Backwards through the air after a hard hit.</summary>
    Thrown,

    /// <summary>Head over heels. Not meant seriously.</summary>
    Funny,
}

/// <summary>
/// How a body falls and where it comes to rest. Every client calculates it alone and gets the same result, because it only
/// depends on the map, the place and the direction of the hit. Bodies never stop players or bullets.
/// </summary>
/// <param name="Yaw">Direction in the end.</param>
/// <param name="Rest">Place of the origin of the figure in the end, on the ground.</param>
/// <param name="Tilt">Angle along the body in radians, on stairs. Positive if the head is higher than the feet.</param>
/// <param name="Turns">Whole turns on the way down.</param>
/// <param name="Hop">How high the body flies in meters.</param>
public readonly record struct FallPlan(FallStyle Style, float Yaw, Vector3 Rest, float Tilt, int Turns, float Hop)
{
    /// <summary>A body needs this much room above the ground.</summary>
    private const float LyingHeight = 0.25f;

    /// <summary>Between the head and a wall.</summary>
    private const float Gap = 0.15f;
    private const float EvenGround = 0.12f;
    private const float SteepestStep = 1.15f;
    private const float DeepestFall = 60;

    /// <summary>Turns away from the best direction, the smaller ones first.</summary>
    private static readonly float[] m_Turns = [0, 0.5f, -0.5f, 1, -1, 1.6f, -1.6f, 2.3f, -2.3f, MathF.PI];

    /// <summary>How far the head and the feet are from the origin in the end, measured in the clips of the figures.</summary>
    public static (float Head, float Feet) ReachOf(FallStyle style) => style switch
    {
        FallStyle.Forward => (1.6f, 0.25f),
        FallStyle.Backward => (1.45f, 0.5f),
        FallStyle.Thrown => (1.1f, 0.8f),
        _ => (0.85f, 1.05f),
    };

    /// <summary>The same number for the same death on every computer.</summary>
    public static uint SeedOf(ushort playerId, Vector3 position)
    {
        uint seed = 2166136261;
        foreach (int part in (ReadOnlySpan<int>)[playerId, (int)MathF.Round(position.X * 50), (int)MathF.Round(position.Y * 50), (int)MathF.Round(position.Z * 50)])
        {
            seed = (seed ^ (uint)part) * 16777619;
            seed ^= seed >> 15;
        }

        return seed;
    }

    /// <summary>A number from 0 to 99 for one question about a death.</summary>
    public static int Roll(uint seed, uint question)
    {
        uint value = (seed ^ (question * 2654435761)) * 2246822519;
        value = (value ^ (value >> 13)) * 3266489917;
        return (int)((value ^ (value >> 16)) % 100);
    }

    /// <param name="push">Direction of the bullet or the blast, or zero if nobody knows it.</param>
    /// <param name="force">0 to 1. From the middle on bodies fly.</param>
    /// <returns>Null if there is no ground below, then nothing can lie there.</returns>
    public static FallPlan? Create(GameMap map, Vector3 position, float yaw, Vector3 push, float force, uint seed, bool funny)
    {
        var flat = new Vector3(push.X, 0, push.Z);
        bool known = flat.LengthSquared() > 1e-4f;
        flat = known ? Vector3.Normalize(flat) : Vector3.Zero;
        bool forward = known ? Vector3.Dot(flat, Ahead(yaw)) > 0 : Roll(seed, 1) < 50;
        FallStyle style = funny ? FallStyle.Funny : forward ? FallStyle.Forward : force > 0.5f ? FallStyle.Thrown : FallStyle.Backward;
        // The direction that lets the head end where the bullet went. Nobody turns further than about 70 degrees for it.
        float best = yaw;
        if (known)
        {
            float wanted = MathF.Atan2(-flat.X, -flat.Z) + (style == FallStyle.Forward ? 0 : MathF.PI);
            best = yaw + Math.Clamp(MathF.IEEERemainder(wanted - yaw, MathF.Tau), -1.2f, 1.2f);
        }

        FallPlan? result = null;
        float smallest = float.MaxValue;
        foreach (float turn in m_Turns)
        {
            if (Rate(map, position, best + turn, style, known ? force : 0) is not (FallPlan plan, float fault))
            {
                continue;
            }

            fault += MathF.Abs(turn) * 0.25f;
            if (fault < smallest)
            {
                (smallest, result) = (fault, plan);
            }
        }

        if (result is not FallPlan chosen || !funny)
        {
            return result;
        }

        return chosen with { Turns = Roll(seed, 2) switch { < 35 => 1, < 60 => 2, < 80 => -1, < 90 => -2, _ => 0 }, Hop = 0.4f + (Roll(seed, 3) * 0.009f) };
    }

    /// <summary>A plan for one direction and how bad it looks: bodies in walls or hanging in the air.</summary>
    private static (FallPlan Plan, float Fault)? Rate(GameMap map, Vector3 position, float yaw, FallStyle style, float force)
    {
        if (GroundBelow(map, position, 0.3f) is not float ground)
        {
            return null;
        }

        (float head, float feet) = ReachOf(style);
        Vector3 way = Ahead(yaw) * (style == FallStyle.Forward ? 1 : -1);
        Vector3 start = position with { Y = ground + LyingHeight };
        float room = Room(map, start, way, head + 1.8f);
        float behind = Room(map, start, -way, feet + head + Gap);
        // A hard hit moves the body, a wall holds it back.
        float slide = style is FallStyle.Thrown or FallStyle.Funny ? 0.4f + (force * 1.1f) : force * 0.3f;
        float shift = MathF.Min(slide, room - head);
        shift = MathF.Max(shift, MathF.Min(0, feet - behind));
        float fault = (MathF.Max(0, head - (room - shift)) * 3) + (MathF.Max(0, feet - (behind + shift)) * 3);

        Vector3 rest = position + (way * shift);
        if (GroundBelow(map, rest, 0.6f) is not float under)
        {
            return null;
        }

        rest.Y = under;
        float tilt = 0;
        float? high = GroundBelow(map, rest + (way * head * 0.85f), SteepestStep);
        float? low = GroundBelow(map, rest - (way * feet * 0.8f), SteepestStep);
        float difference = (high ?? under - 5) - (low ?? under - 5);
        if (MathF.Abs(difference) > EvenGround)
        {
            float? middle = GroundBelow(map, rest + (way * head * 0.4f), SteepestStep);
            float length = (head * 0.85f) + (feet * 0.8f);
            bool stairs = middle is float between && MathF.Abs(difference) < SteepestStep && MathF.Abs(between - ((high!.Value + low!.Value) / 2)) < 0.35f;
            if (stairs)
            {
                tilt = MathF.Atan2(difference, length);
                fault += 0.4f;
            }
            else
            {
                // Over an edge. Better than inside of a wall, worse than everything else.
                fault += MathF.Min(2, 0.5f + MathF.Abs(difference));
            }
        }

        return (new FallPlan(style, yaw, rest, tilt, 0, style == FallStyle.Thrown ? 0.15f : 0), fault);
    }

    private static Vector3 Ahead(float yaw) => new(-MathF.Sin(yaw), 0, -MathF.Cos(yaw));

    private static float Room(GameMap map, Vector3 start, Vector3 way, float range) => (map.FirstHit(start, way, range)?.Distance ?? range) - Gap;

    /// <param name="step">Ground that is up to this much higher than the point counts as well.</param>
    private static float? GroundBelow(GameMap map, Vector3 point, float step)
    {
        float highest = float.MinValue;
        foreach (MapBox box in map.Boxes)
        {
            Aabb bounds = box.Bounds;
            if (point.X >= bounds.Min.X && point.X <= bounds.Max.X && point.Z >= bounds.Min.Z && point.Z <= bounds.Max.Z
                && bounds.Max.Y <= point.Y + step && bounds.Max.Y > highest)
            {
                highest = bounds.Max.Y;
            }
        }

        return highest > point.Y - DeepestFall ? highest : null;
    }
}
