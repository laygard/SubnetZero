using System;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>
/// Recoil in four parts: a quick kick, the fixed pattern with a small random part, a moment of holding against it, and a soft return.
/// Runs on server and client. What it leaves in the state is both the direction of the next shot and the climb of the view,
/// so the crosshair never lies.
/// </summary>
public static class Recoil
{
    /// <summary>The kick is over after about three ticks.</summary>
    private const float KickPerSecond = 40;

    /// <summary>The return starts gently instead of with a jerk.</summary>
    private const float EaseSeconds = 0.12f;

    /// <summary>How much of an earlier deviation from the pattern stays with every shot.</summary>
    private const float DeviationKept = 0.75f;

    /// <summary>At the end of a pattern its steps are tiny, but the weapon still shakes.</summary>
    private const float SmallestShake = 0.35f;

    /// <summary>The first shots are as accurate as ever.</summary>
    private const float ShotsWithoutBloom = 2;

    private const float MostHeat = 100;

    public static void Clear(ref PlayerState state)
    {
        (state.RecoilOffset, state.RecoilGoal) = (Vector2.Zero, Vector2.Zero);
        (state.RecoilShots, state.Heat, state.RecoilWait) = (0, 0, 0);
    }

    /// <summary>Another weapon starts its own pattern. The view still comes back smoothly.</summary>
    public static void ChangeWeapon(ref PlayerState state) => (state.RecoilShots, state.Heat) = (0, 0);

    /// <summary>Once per tick, before a shot.</summary>
    public static void Step(ref PlayerState state, Weapon weapon, int tickRate)
    {
        if (state.RecoilWait > 0)
        {
            state.RecoilWait--;
        }
        else if (state.RecoilGoal != Vector2.Zero || state.RecoilShots > 0 || state.Heat > 0)
        {
            int easeTicks = Math.Max(1, (int)(EaseSeconds * tickRate));
            state.RecoilWait = (short)Math.Max(state.RecoilWait - 1, -easeTicks);
            float ease = -state.RecoilWait / (float)easeTicks;
            float share = MathF.Min(0.9f, weapon.RecoilRecoveryPerSecond * ease / tickRate);
            // Together with the view goes the place in the pattern, so a shot in between continues where the view is.
            state.RecoilShots = Settle(state.RecoilShots, share, 0.4f / tickRate);
            state.Heat = Settle(state.Heat, share, 2f / tickRate);
            float length = state.RecoilGoal.Length();
            state.RecoilGoal = length < 1e-6f ? Vector2.Zero : state.RecoilGoal * (Settle(length, share, 0.008f / tickRate) / length);
        }

        Vector2 way = state.RecoilGoal - state.RecoilOffset;
        state.RecoilOffset = way.LengthSquared() < 1e-12f ? state.RecoilGoal : state.RecoilOffset + (way * MathF.Min(1, KickPerSecond / tickRate));
    }

    /// <summary>After every shot. The cooldown of the state already belongs to the next one.</summary>
    /// <param name="continues">The next shot comes as soon as the weapon is ready, so nothing returns before it.</param>
    public static void Kick(ref PlayerState state, Weapon weapon, uint seed, bool continues, int tickRate)
    {
        Vector2 before = weapon.RecoilAt(state.RecoilShots);
        state.RecoilShots = MathF.Min(state.RecoilShots + 1, weapon.Recoil.Count - 1);
        Vector2 after = weapon.RecoilAt(state.RecoilShots);
        float strength = MathF.Max((after - before).Length(), weapon.RecoilAt(1).Length() * SmallestShake) * weapon.RecoilShake;
        uint random = Mix(seed);
        float side = ((random & 0xFFFF) / 32767.5f) - 1;
        float up = ((random >> 16) / 32767.5f) - 1;
        state.RecoilGoal = after + ((state.RecoilGoal - before) * DeviationKept) + new Vector2(side * strength, up * strength * 0.5f);
        state.Heat = MathF.Min(state.Heat + 1, MostHeat);
        int hold = (int)MathF.Ceiling(weapon.RecoilHold * tickRate);
        state.RecoilWait = (short)Math.Min(short.MaxValue, continues ? Math.Max(hold, state.CooldownTicks + 2) : hold);
    }

    /// <summary>Additional spread in degrees after many shots in a row.</summary>
    public static float BloomOf(in PlayerState state, Weapon weapon) =>
        MathF.Min(weapon.MostBloom, weapon.BloomEachShot * MathF.Max(0, state.Heat - ShotsWithoutBloom));

    private static float Settle(float value, float share, float least) => MathF.Max(0, (value * (1 - share)) - least);

    /// <summary>Not the same numbers as those for the pellets of the shot.</summary>
    private static uint Mix(uint value)
    {
        value = (value ^ (value >> 16)) * 0x45D9F3Bu;
        value = (value ^ (value >> 16)) * 0x45D9F3Bu;
        return value ^ (value >> 16);
    }
}
