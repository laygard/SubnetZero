using System;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>What has left a trace on a loose thing.</summary>
public enum DecorHitKind : byte
{
    /// <summary>Goes through and leaves a hole on both sides.</summary>
    Bullet,

    /// <summary>A blade or a crowbar.</summary>
    Blow,

    /// <summary>An explosion blackens and dents the side it came from.</summary>
    Blast,
}

/// <summary>One trace on a loose thing. It is kept as seen from the model, so it stays where it is when the thing falls over.</summary>
/// <param name="At">A point on the way of the bullet, or the place that is closest to an explosion. In meters, from the origin of the model.</param>
/// <param name="Way">Where it went, with a length of 1.</param>
/// <param name="Strength">0 to 1.</param>
public readonly record struct DecorHit(DecorHitKind Kind, Vector3 At, Vector3 Way, float Strength)
{
    /// <summary>What travels over the network, in thousandths of a meter.</summary>
    public const float UnitsPerMeter = 1000;
}

/// <summary>A loose thing gets a push. Sent once, everybody calculates the way to the end on their own.</summary>
/// <param name="Seconds">When it begins, on the clock of the server.</param>
/// <param name="Velocity">In the first moment, in meters per second.</param>
/// <param name="Spin">In radians per second.</param>
/// <param name="End">Middle of the thing when it lies still.</param>
/// <param name="Duration">In seconds, 0 for something that lies there already.</param>
/// <param name="Afloat">It ends on the water.</param>
public readonly record struct DecorPush(int Index, double Seconds, Vector3 Velocity, Vector3 Spin, Vector3 End, Quaternion EndTurn, float Duration, bool Afloat)
{
    /// <summary>Steps in which speed and spin are sent.</summary>
    public const float SpeedUnits = 256;
    public const float TurnUnits = 32767;
    public const float DurationUnits = 1000;

    /// <summary>What is left of a number after it was sent. The server calculates with it, too, so that everybody gets the same way.</summary>
    public static Vector3 Rounded(Vector3 speed) => new(Units(speed.X) / SpeedUnits, Units(speed.Y) / SpeedUnits, Units(speed.Z) / SpeedUnits);

    public static Quaternion Rounded(Quaternion turn) => Quaternion.Normalize(new Quaternion(
        MathF.Round(turn.X * TurnUnits) / TurnUnits, MathF.Round(turn.Y * TurnUnits) / TurnUnits, MathF.Round(turn.Z * TurnUnits) / TurnUnits, MathF.Round(turn.W * TurnUnits) / TurnUnits));

    public static short Units(float speed) => (short)Math.Clamp(MathF.Round(speed * SpeedUnits), -short.MaxValue, short.MaxValue);
}
