using System;
using System.Collections.Generic;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>Weapon and ammunition in one slot.</summary>
public record struct WeaponSlot(byte Weapon, short Magazine, short Reserve);

/// <summary>Everything needed to reproduce a shot on every computer.</summary>
/// <param name="Yaw">Center of the shot including recoil.</param>
/// <param name="Spread">Radius of the cone in radians.</param>
public readonly record struct Shot(byte Weapon, Vector3 Origin, float Yaw, float Pitch, float Spread, uint Seed)
{
    /// <summary>Directions of all pellets. The same seed gives the same result everywhere.</summary>
    public IEnumerable<Vector3> Directions(int pellets)
    {
        uint random = Seed | 1;
        for (int i = 0; i < pellets; i++)
        {
            // The square root spreads the hits evenly over the circle instead of clustering them in the middle.
            float radius = Spread * MathF.Sqrt(Next(ref random));
            float angle = MathF.Tau * Next(ref random);
            yield return PlayerState.DirectionFromAngles(Yaw + (radius * MathF.Cos(angle)), Pitch + (radius * MathF.Sin(angle)));
        }
    }

    private static float Next(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (state >> 8) / (float)(1 << 24);
    }
}

/// <summary>Switching, reloading, recoil and firing. Runs on server and client like the movement.</summary>
public static class WeaponHandling
{
    private const float SwitchSeconds = 0.35f;
    private const float CrouchSpreadFactor = 0.7f;

    public static void Equip(ref PlayerState state, WeaponCatalog weapons, byte primary, byte secondary)
    {
        state.Primary = Full(weapons, weapons.Fitting(primary, 1));
        state.Secondary = Full(weapons, weapons.Fitting(secondary, 2));
        state.Melee = Full(weapons, weapons.Fitting(0, 3));
        state.ActiveSlot = 1;
        state.CooldownTicks = 0;
        state.ReloadTicks = 0;
        state.RecoilShots = 0;
        state.Zoomed = false;
    }

    /// <summary>Puts a full weapon into its slot and into the hands.</summary>
    public static void Give(ref PlayerState state, WeaponCatalog weapons, byte number)
    {
        state.ActiveSlot = (byte)weapons[number].Slot;
        ActiveSlot(ref state) = Full(weapons, number);
        state.CooldownTicks = 0;
        state.ReloadTicks = 0;
        state.RecoilShots = 0;
    }

    /// <summary>Call once per input, after the movement. Returns the shot fired in this tick, if any.</summary>
    public static Shot? Step(ref PlayerState state, in PlayerInput input, WeaponCatalog weapons, MovementSettings movement, int tickRate)
    {
        if (state.CooldownTicks > 0)
        {
            state.CooldownTicks--;
        }

        if (input.Slot is >= 1 and <= 3 && input.Slot != state.ActiveSlot)
        {
            state.ActiveSlot = input.Slot;
            state.CooldownTicks = (ushort)MathF.Ceiling(SwitchSeconds * tickRate);
            state.ReloadTicks = 0;
            state.RecoilShots = 0;
        }

        ref WeaponSlot slot = ref ActiveSlot(ref state);
        Weapon weapon = weapons[slot.Weapon];
        UpdateReload(ref state, ref slot, weapon, input, tickRate);
        state.Zoomed = weapon.HasZoom && input.Buttons.HasFlag(InputButtons.Zoom) && state.ReloadTicks == 0;

        bool trigger = input.Buttons.HasFlag(InputButtons.Fire);
        bool pulled = trigger && (weapon.Automatic || !state.TriggerHeld);
        state.TriggerHeld = trigger;
        if (!pulled || state.CooldownTicks > 0 || state.ReloadTicks > 0 || (weapon.Magazine > 0 && slot.Magazine == 0))
        {
            if (state.CooldownTicks == 0)
            {
                state.RecoilShots = MathF.Max(0, state.RecoilShots - (weapon.RecoilRecoveryPerSecond / tickRate));
            }

            // Semi-automatic: a click that came slightly too early still counts once the weapon is ready.
            if (pulled && !weapon.Automatic && state.CooldownTicks > 0)
            {
                state.TriggerHeld = false;
            }

            return null;
        }

        Vector2 recoil = weapon.RecoilAt(state.RecoilShots);
        var shot = new Shot(
            slot.Weapon, state.EyePosition, input.Yaw + recoil.X, Math.Clamp(input.Pitch + recoil.Y, -PlayerInput.MaxPitch, PlayerInput.MaxPitch),
            SpreadOf(state, weapon, movement), (input.Sequence * 2654435761u) ^ 0x5A5A5A5A);
        state.CooldownTicks = (ushort)weapon.FireIntervalTicks(tickRate);
        state.RecoilShots = MathF.Min(state.RecoilShots + 1, weapon.Recoil.Count - 1);
        if (weapon.Magazine > 0)
        {
            slot.Magazine--;
        }

        return shot;
    }

    /// <summary>Current inaccuracy in radians. Also used for the size of the crosshair.</summary>
    public static float SpreadOf(in PlayerState state, Weapon weapon, MovementSettings movement)
    {
        float degrees;
        if (!state.OnGround)
        {
            degrees = weapon.SpreadInAir;
        }
        else
        {
            // Walking slowly is still accurate, only above walking speed it gets worse.
            float speed = new Vector2(state.Velocity.X, state.Velocity.Z).Length();
            float running = Math.Clamp((speed - (movement.WalkSpeed * 0.6f)) / (movement.RunSpeed - (movement.WalkSpeed * 0.6f)), 0, 1);
            float standing = state.Zoomed ? weapon.ZoomSpread : weapon.SpreadStanding;
            degrees = standing + ((weapon.SpreadRunning - standing) * running);
            if (state.Crouching)
            {
                degrees *= CrouchSpreadFactor;
            }
        }

        return MathF.Max(0, degrees) * MathF.PI / 180f;
    }

    public static float SpeedFactor(in PlayerState state, WeaponCatalog weapons)
    {
        Weapon weapon = weapons[state.Active.Weapon];
        return weapon.SpeedFactor * (state.Zoomed ? weapon.ZoomSpeedFactor : 1);
    }

    private static void UpdateReload(ref PlayerState state, ref WeaponSlot slot, Weapon weapon, in PlayerInput input, int tickRate)
    {
        if (state.ReloadTicks > 0)
        {
            if (--state.ReloadTicks == 0)
            {
                short amount = (short)Math.Min(weapon.Magazine - slot.Magazine, slot.Reserve);
                slot.Magazine += amount;
                slot.Reserve -= amount;
                state.RecoilShots = 0;
            }

            return;
        }

        bool wanted = input.Buttons.HasFlag(InputButtons.Reload) || slot.Magazine == 0;
        if (wanted && state.CooldownTicks == 0 && slot.Magazine < weapon.Magazine && slot.Reserve > 0)
        {
            state.ReloadTicks = (ushort)MathF.Ceiling(weapon.ReloadSeconds * tickRate);
        }
    }

    private static ref WeaponSlot ActiveSlot(ref PlayerState state)
    {
        if (state.ActiveSlot == 1)
        {
            return ref state.Primary;
        }

        if (state.ActiveSlot == 2)
        {
            return ref state.Secondary;
        }

        return ref state.Melee;
    }

    private static WeaponSlot Full(WeaponCatalog weapons, byte number) =>
        new(number, (short)weapons[number].Magazine, (short)weapons[number].Reserve);
}
