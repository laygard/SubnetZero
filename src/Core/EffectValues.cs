using System;

namespace SubnetZero.Core;

/// <summary>What all timed effects on a player change together. Part of the state, so clients predict it like the rest.</summary>
/// <param name="Grip">How quickly somebody gets going and stops on the ground. Little of it is like ice.</param>
/// <param name="Spread">Degrees that are added to the spread of every weapon.</param>
/// <param name="Size">Of the figure and of what can be hit. What bumps into walls stays the same, so nobody gets stuck.</param>
/// <param name="Inverted">Forward is back and left is right.</param>
/// <param name="Hopping">Jumps again and again.</param>
/// <param name="SingleShot">Every magazine holds only one shot.</param>
/// <param name="Unarmed">Cannot use any weapon.</param>
public readonly record struct EffectValues(float Speed, float Gravity, float Jump, float Grip, float Spread, float Size, bool Inverted, bool Hopping, bool SingleShot, bool Unarmed = false)
{
    public const float MinSize = 0.3f;
    public const float MaxSize = 3;

    public static EffectValues None => new(1, 1, 1, 1, 0, 1, false, false, false);

    /// <summary>Several effects at the same time.</summary>
    public EffectValues With(in EffectValues other) => new(
        Math.Clamp(Speed * other.Speed, 0, 5), Math.Clamp(Gravity * other.Gravity, -1, 5), Math.Clamp(Jump * other.Jump, 0, 5), Math.Clamp(Grip * other.Grip, 0.01f, 5),
        Math.Clamp(Spread + other.Spread, 0, 45), Math.Clamp(Size * other.Size, MinSize, MaxSize), Inverted || other.Inverted, Hopping || other.Hopping, SingleShot || other.SingleShot, Unarmed || other.Unarmed);
}
