using System;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>
/// Movement step. Server and client run exactly this code; tiny platform differences are corrected by the server,
/// so client-side prediction works across operating systems.
/// </summary>
public static class PlayerMovement
{
    private const float Skin = 0.001f;
    private const float EyeLiftPerSecond = 5;

    /// <summary>Meters between the lifted eyes and a wall.</summary>
    private const float EyeRoom = 0.15f;

    public static void Step(ref PlayerState state, in PlayerInput input, GameMap map, MovementSettings settings, float deltaSeconds, float speedFactor = 1)
    {
        state.Yaw = input.Yaw;
        state.Pitch = input.Pitch;
        state.WaterLevel += state.WaterSpeed * deltaSeconds;
        bool swims = state.Swims;
        // Swimmers stretch out, crouching means diving.
        UpdateCrouch(ref state, swims ? input with { Buttons = input.Buttons & ~InputButtons.Crouch } : input, map);

        EffectValues effects = state.Effects;
        Vector3 wish = state.Frozen ? Vector3.Zero : effects.Inverted ? -WishDirection(input) : WishDirection(input);
        // Pulling the legs up in a jump does not slow down.
        float speed = state.Crouching && state.OnGround ? settings.CrouchSpeed
            : input.Buttons.HasFlag(InputButtons.Walk) ? settings.WalkSpeed
            : settings.RunSpeed;
        float factor = speedFactor * state.Modifiers.Speed * effects.Speed;
        speed *= factor * Swimming.SpeedFactor(state.WaterDepth);
        float maxChange = (state.OnGround ? settings.GroundAcceleration * effects.Grip : settings.AirAcceleration) * deltaSeconds;
        var horizontal = new Vector3(state.Velocity.X, 0f, state.Velocity.Z);
        // In the air, no input means keeping momentum instead of braking.
        if (state.OnGround || wish != Vector3.Zero)
        {
            horizontal = MoveTowards(horizontal, wish * speed, maxChange);
        }

        float vertical = state.Velocity.Y;
        bool jump = input.Buttons.HasFlag(InputButtons.Jump) && !state.Frozen;
        if (state.OnGround)
        {
            state.AirJumpsUsed = 0;
        }

        if (state.OnGround && (jump || (effects.Hopping && !state.Frozen)))
        {
            vertical = settings.JumpSpeed * state.Modifiers.Jump * effects.Jump;
        }
        else if (jump && !state.JumpHeld && state.AirJumpsUsed < state.Modifiers.AirJumps)
        {
            // In the air every jump needs its own key press.
            state.AirJumpsUsed++;
            vertical = settings.JumpSpeed * state.Modifiers.Jump * effects.Jump;
        }

        state.JumpHeld = jump;
        float gravity = settings.Gravity * state.Modifiers.Gravity * effects.Gravity;
        vertical = MathF.Max(vertical - (gravity * deltaSeconds), -settings.MaxFallSpeed);
        if (swims)
        {
            float forward = Axis(input.Buttons, InputButtons.Forward, InputButtons.Back) * (effects.Inverted ? -1 : 1);
            Vector3 swum = Swimming.Step(state, input, map, wish, forward, factor, gravity, deltaSeconds);
            (horizontal, vertical) = (swum, swum.Y);
        }

        state.Velocity = new Vector3(horizontal.X, vertical, horizontal.Z);
        bool canStep = state.OnGround && vertical <= 0;
        state.OnGround = false;
        MoveSideways(ref state, map, deltaSeconds, canStep);
        MoveAxis(ref state, map, 1, state.Velocity.Y * deltaSeconds);
        StayInside(ref state, map);
        LiftEyes(ref state, map, effects.Size, deltaSeconds);
    }

    /// <summary>Whoever is huge looks down on the others, but never through a ceiling.</summary>
    private static void LiftEyes(ref PlayerState state, GameMap map, float size, float deltaSeconds)
    {
        if (size == 1 && state.EyeLift == 0)
        {
            return;
        }

        float usual = state.Height - PlayerState.EyeBelowTop;
        float wanted = MathF.Max(usual * (size - 1), 0.25f - usual);
        float lift = state.EyeLift + Math.Clamp(wanted - state.EyeLift, -EyeLiftPerSecond * deltaSeconds, EyeLiftPerSecond * deltaSeconds);
        if (lift > 0)
        {
            Vector3 eye = state.Position + new Vector3(0, usual, 0);
            var way = new Aabb(eye - new Vector3(EyeRoom, 0, EyeRoom), eye + new Vector3(EyeRoom, lift + EyeRoom, EyeRoom));
            foreach (MapBox box in map.Boxes)
            {
                if (box.Bounds.Overlaps(way))
                {
                    lift = Math.Clamp(box.Bounds.Min.Y - EyeRoom - eye.Y, 0, lift);
                }
            }
        }

        state.EyeLift = lift;
    }

    /// <summary>With little gravity one could jump over everything, even over the invisible border.</summary>
    private static void StayInside(ref PlayerState state, GameMap map)
    {
        for (int axis = 0; axis <= 2; axis += 2)
        {
            float inside = Math.Clamp(state.Position[axis], map.EdgeMin[axis] + PlayerState.HalfWidth, map.EdgeMax[axis] - PlayerState.HalfWidth);
            if (inside != state.Position[axis])
            {
                state.Position[axis] = inside;
                state.Velocity[axis] = 0;
            }
        }
    }

    private static void MoveSideways(ref PlayerState state, GameMap map, float deltaSeconds, bool canStep)
    {
        PlayerState before = state;
        MoveAxis(ref state, map, 0, before.Velocity.X * deltaSeconds);
        MoveAxis(ref state, map, 2, before.Velocity.Z * deltaSeconds);
        if (!canStep || state.Velocity == before.Velocity)
        {
            return;
        }

        // Something was in the way. Try the same movement a little higher, so stairs can be walked.
        PlayerState raised = before;
        MoveAxis(ref raised, map, 1, PlayerState.StepHeight);
        MoveAxis(ref raised, map, 0, before.Velocity.X * deltaSeconds);
        MoveAxis(ref raised, map, 2, before.Velocity.Z * deltaSeconds);
        MoveAxis(ref raised, map, 1, -PlayerState.StepHeight);
        if (raised.OnGround && HorizontalDistance(before, raised) > HorizontalDistance(before, state) + 0.0001f)
        {
            state = raised with { Velocity = new Vector3(raised.Velocity.X, before.Velocity.Y, raised.Velocity.Z), OnGround = false };
        }
    }

    private static float HorizontalDistance(in PlayerState from, in PlayerState to) =>
        new Vector2(to.Position.X - from.Position.X, to.Position.Z - from.Position.Z).Length();

    private static void UpdateCrouch(ref PlayerState state, in PlayerInput input, GameMap map)
    {
        float lift = PlayerState.StandingHeight - PlayerState.CrouchingHeight;
        if (input.Buttons.HasFlag(InputButtons.Crouch))
        {
            // In the air the legs are pulled up instead of lowering the head. That way one reaches higher ledges.
            Vector3 raised = state.Position + new Vector3(0, lift, 0);
            if (!state.Crouching && !state.OnGround && map.IsFree(PlayerState.BoundsAt(raised, PlayerState.CrouchingHeight)))
            {
                state.Position = raised;
            }

            state.Crouching = true;
        }
        else if (state.Crouching && !state.OnGround && map.IsFree(PlayerState.BoundsAt(state.Position - new Vector3(0, lift, 0), PlayerState.StandingHeight)))
        {
            state.Position.Y -= lift;
            state.Crouching = false;
        }
        else if (state.Crouching && map.IsFree(PlayerState.BoundsAt(state.Position, PlayerState.StandingHeight)))
        {
            state.Crouching = false;
        }
    }

    private static Vector3 WishDirection(in PlayerInput input)
    {
        float forward = Axis(input.Buttons, InputButtons.Forward, InputButtons.Back);
        float right = Axis(input.Buttons, InputButtons.Right, InputButtons.Left);
        if (forward == 0f && right == 0f)
        {
            return Vector3.Zero;
        }

        float sin = MathF.Sin(input.Yaw);
        float cos = MathF.Cos(input.Yaw);
        var direction = new Vector3((-sin * forward) + (cos * right), 0f, (-cos * forward) - (sin * right));
        return Vector3.Normalize(direction);
    }

    private static float Axis(InputButtons buttons, InputButtons positive, InputButtons negative) =>
        (buttons.HasFlag(positive) ? 1f : 0f) - (buttons.HasFlag(negative) ? 1f : 0f);

    private static Vector3 MoveTowards(Vector3 current, Vector3 target, float maxChange)
    {
        Vector3 difference = target - current;
        float length = difference.Length();
        return length <= maxChange || length < 1e-6f ? target : current + (difference / length * maxChange);
    }

    /// <summary>Moves along one axis and stops at the first box. Swept, so high speeds cannot tunnel through walls.</summary>
    private static void MoveAxis(ref PlayerState state, GameMap map, int axis, float distance)
    {
        if (distance == 0f)
        {
            return;
        }

        Aabb bounds = state.Bounds;
        Vector3 min = bounds.Min;
        Vector3 max = bounds.Max;
        if (distance > 0f)
        {
            max[axis] += distance;
        }
        else
        {
            min[axis] += distance;
        }

        var swept = new Aabb(min, max);
        float allowed = distance;
        bool blocked = false;
        foreach (MapBox box in map.Boxes)
        {
            if (!box.Bounds.Overlaps(swept))
            {
                continue;
            }

            float room = distance > 0f
                ? MathF.Max(0f, box.Bounds.Min[axis] - bounds.Max[axis] - Skin)
                : MathF.Min(0f, box.Bounds.Max[axis] - bounds.Min[axis] + Skin);
            if (MathF.Abs(room) < MathF.Abs(allowed))
            {
                allowed = room;
            }

            blocked = true;
        }

        state.Position[axis] += allowed;
        if (blocked)
        {
            state.Velocity[axis] = 0f;
            if (axis == 1 && distance < 0f)
            {
                state.OnGround = true;
            }
        }
    }
}
