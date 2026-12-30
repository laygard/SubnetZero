using System;

namespace SubnetZero.Core;

/// <param name="Second">When it flashes, in seconds since the start of the server.</param>
/// <param name="Yaw">Where it is seen from everywhere on the map, in radians. 0 is -Z.</param>
/// <param name="Meters">How far away. Decides how bright it is, and when and how one hears it.</param>
/// <param name="Shape">0 to 1, for the look of the bolt and the choice of the sound.</param>
public readonly record struct Lightning(double Second, float Yaw, float Meters, float Shape)
{
    private const float MetersPerSecond = 343;

    /// <summary>Longest flicker of one flash.</summary>
    public const float Seconds = 0.9f;

    /// <summary>Seconds between the light and the first sound.</summary>
    public float Delay => Meters / MetersPerSecond;

    /// <summary>1 for one right behind the houses.</summary>
    public float Strength => Math.Clamp(1.15f - (Meters / 4200), 0.25f, 1);

    /// <summary>Brightness at a moment, 0 to <see cref="Strength"/>.</summary>
    /// <param name="calm">One soft glow instead of several quick flashes, for people whom flicker hurts. It lights the map as well, and as long.</param>
    public float At(double second, bool calm)
    {
        float since = (float)(second - Second);
        if (since < 0 || since >= Seconds)
        {
            return 0;
        }

        if (calm)
        {
            float half = MathF.Sin(since / Seconds * MathF.PI);
            return Strength * 0.55f * half * half;
        }

        // The first stroke and one or two more through the same channel. Never more than three in a second.
        float light = MathF.Exp(-since * 13);
        light = MathF.Max(light, Stroke(since - 0.34f) * (0.55f + (Shape * 0.45f)));
        light = Shape > 0.5f ? MathF.Max(light, Stroke(since - 0.68f) * 0.5f) : light;
        return Strength * light;
    }

    private static float Stroke(float since) => since < 0 ? 0 : MathF.Exp(-since * 11);
}

/// <summary>When and where it flashes during a storm. It only depends on the time of the server, so nothing has to be sent and nobody sees more than others.</summary>
public static class StormPlan
{
    /// <summary>One flash falls into each of these spans.</summary>
    public const double Span = 15;

    private const float Nearest = 350;
    private const float Farthest = 4200;

    public static Lightning Of(long number)
    {
        double second = (number * Span) + (Roll(number, 0) * (Span - 3)) + 1;
        // Most are far away.
        float share = Roll(number, 2);
        return new Lightning(second, Roll(number, 1) * MathF.Tau, Nearest + (MathF.Sqrt(share) * (Farthest - Nearest)), Roll(number, 3));
    }

    /// <summary>The flash that belongs to a moment. It may still be ahead.</summary>
    public static Lightning Around(double second) => Of((long)Math.Floor(second / Span));

    /// <summary>The same on every computer, unlike the random numbers of the system.</summary>
    private static float Roll(long number, uint kind)
    {
        uint value = ((uint)number * 1597334677u) ^ (kind * 2654435769u) ^ 0x5A17u;
        value = (value ^ (value >> 16)) * 2246822519u;
        value = (value ^ (value >> 13)) * 3266489917u;
        value ^= value >> 16;
        return (value >> 8) / 16777216f;
    }
}
