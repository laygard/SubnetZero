using System;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// How things leave that the player does not want to lie around: they stay for a few seconds, so that one sees what has happened,
/// and then sink into the ground. Only for the eye, every player decides for the own screen.
/// </summary>
public static class Leftovers
{
    /// <summary>How long something lies still before it leaves.</summary>
    public const float Seconds = 5;
    public const float SinkSeconds = 1.2f;

    /// <summary>For marks, which fade within the last of these seconds.</summary>
    public const float MarkSeconds = 8;

    /// <summary>How much of the way into the ground is done, 0 to 1.</summary>
    /// <param name="age">Seconds since it came to rest.</param>
    public static float SunkAt(float age) => Mathf.SmoothStep(0, 1, Math.Clamp((age - Seconds) / SinkSeconds, 0, 1));

    public static bool IsGoneAt(float age) => age >= Seconds + SinkSeconds;
}
