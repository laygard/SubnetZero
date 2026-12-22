using System;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>Everything the movement simulation needs. A value type, so history and replay are plain copies.</summary>
public struct PlayerState
{
    public const float HalfWidth = 0.4f;
    public const float StandingHeight = 1.8f;
    public const float CrouchingHeight = 1.3f;
    public const float EyeBelowTop = 0.15f;

    /// <summary>Center of the feet.</summary>
    public Vector3 Position;
    public Vector3 Velocity;
    public float Yaw;
    public float Pitch;
    public bool OnGround;
    public bool Crouching;
    public int FireCooldownTicks;

    public readonly float Height => Crouching ? CrouchingHeight : StandingHeight;

    public readonly Vector3 EyePosition => Position + new Vector3(0f, Height - EyeBelowTop, 0f);

    public readonly Vector3 LookDirection => DirectionFromAngles(Yaw, Pitch);

    public readonly Aabb Bounds => BoundsAt(Position, Height);

    public static Aabb BoundsAt(Vector3 position, float height) => new(
        position + new Vector3(-HalfWidth, 0f, -HalfWidth),
        position + new Vector3(HalfWidth, height, HalfWidth));

    public static Vector3 DirectionFromAngles(float yaw, float pitch)
    {
        float cosPitch = MathF.Cos(pitch);
        return new Vector3(-MathF.Sin(yaw) * cosPitch, MathF.Sin(pitch), -MathF.Cos(yaw) * cosPitch);
    }
}
