using System;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>What water does to the movement of a body. Part of <see cref="PlayerMovement"/>, so server and client calculate the same.</summary>
internal static class Swimming
{
    /// <summary>Depth of the feet when a swimmer rests, with the eyes just above the surface.</summary>
    private const float FloatDepth = 1.45f;

    /// <summary>Not even with strong strokes the body comes out further than this.</summary>
    private const float HighestDepth = 1.35f;
    private const float KneeDepth = 0.5f;
    private const float KneeSpeed = 0.75f;
    private const float ChestSpeed = 0.5f;

    private const float SwimSpeed = 3.2f;
    private const float UpSpeed = 2.4f;
    private const float DownSpeed = 2.2f;
    private const float Buoyancy = 0.5f;
    private const float Acceleration = 14;

    /// <summary>Water stops a long fall within a few meters.</summary>
    private const float Braking = 90;
    private const float FastFall = 4;

    /// <summary>Faster upwards than any stroke: somebody pulls out of the water.</summary>
    private const float ClimbSpeed = 3;
    private const float DeepestClimb = 1.9f;
    private const float HighestEdge = 1f;
    private const float Grasp = 0.3f;

    /// <summary>Wading: a quarter slower up to the knees, half up to the chest.</summary>
    public static float SpeedFactor(float depth) => depth <= 0 ? 1
        : depth < KneeDepth ? float.Lerp(1, KneeSpeed, depth / KneeDepth)
        : float.Lerp(KneeSpeed, ChestSpeed, Math.Min(1, (depth - KneeDepth) / (PlayerState.SwimDepth - KneeDepth)));

    /// <summary>New velocity of a swimmer.</summary>
    /// <param name="wish">Wanted direction on the plane, or zero.</param>
    /// <param name="forward">1 forwards, -1 backwards. Below the surface one swims where one looks.</param>
    /// <param name="factor">How much faster or slower this player is than usual.</param>
    public static Vector3 Step(in PlayerState state, in PlayerInput input, GameMap map, Vector3 wish, float forward, float factor, float gravity, float deltaSeconds)
    {
        float depth = state.WaterDepth;
        bool up = input.Buttons.HasFlag(InputButtons.Jump) && !state.Frozen, down = input.Buttons.HasFlag(InputButtons.Crouch) && !state.Frozen;
        float vertical = state.Velocity.Y;
        float speed = SwimSpeed * factor;
        float pitch = state.HeadUnderWater && wish != Vector3.Zero ? input.Pitch * forward : 0;
        var horizontal = Vector3.Lerp(new Vector3(state.Velocity.X, 0, state.Velocity.Z), wish * speed * MathF.Cos(pitch), Math.Min(1, deltaSeconds * 6));

        if (vertical > ClimbSpeed && depth < DeepestClimb)
        {
            return horizontal with { Y = vertical - (gravity * deltaSeconds) };
        }

        if (up && depth < DeepestClimb && wish != Vector3.Zero && EdgeAhead(state, map, wish) is float edge)
        {
            return horizontal with { Y = MathF.Max(MathF.Sqrt(2 * MathF.Max(gravity, 0.1f) * (edge - state.Position.Y + 0.15f)), ClimbSpeed + 0.5f) };
        }

        float target = up ? UpSpeed * factor : down ? -DownSpeed * factor : Math.Clamp((depth - FloatDepth) * 2, -Buoyancy, Buoyancy);
        target += MathF.Sin(pitch) * speed;
        target = MathF.Min(target, MathF.Max((depth - HighestDepth) * 6, -Buoyancy));
        float change = (vertical < -FastFall ? Braking : Acceleration) * deltaSeconds;
        return horizontal with { Y = vertical + Math.Clamp(target - vertical, -change, change) };
    }

    /// <summary>Height of an edge in front of the swimmer that can be reached, with room to stand or crouch on it.</summary>
    private static float? EdgeAhead(in PlayerState state, GameMap map, Vector3 wish)
    {
        Aabb reach = PlayerState.BoundsAt(state.Position + (wish * Grasp), PlayerState.StandingHeight + HighestEdge);
        float? edge = null;
        foreach (MapBox box in map.Boxes)
        {
            float top = box.Bounds.Max.Y;
            if (box.Bounds.Overlaps(reach) && top > state.Position.Y + PlayerState.StepHeight && top < state.WaterLevel + HighestEdge && (edge is null || top > edge)
                && map.IsFree(PlayerState.BoundsAt((state.Position + (wish * Grasp)) with { Y = top + 0.02f }, PlayerState.CrouchingHeight))
                && map.IsFree(PlayerState.BoundsAt(state.Position with { Y = top + 0.02f }, PlayerState.CrouchingHeight)))
            {
                edge = top;
            }
        }

        return edge;
    }
}
