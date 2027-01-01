using System;
using System.Collections.Generic;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>Weapon and ammunition in one slot. For grenades the magazine is the number that is carried.</summary>
/// <param name="Mode">Position in the list of the weapon's fire modes. Stays with a weapon that is dropped.</param>
public record struct WeaponSlot(byte Weapon, short Magazine, short Reserve, byte Mode = 0)
{
    public const byte NoWeapon = byte.MaxValue;

    public static WeaponSlot None => new(NoWeapon, 0, 0);

    public readonly bool IsEmpty => Weapon == NoWeapon;
}

/// <summary>A throw with one key: draw, throw, back to the weapon.</summary>
public enum QuickThrow : byte
{
    None,

    /// <summary>The grenade comes into the hand and flies as soon as it is there.</summary>
    Drawing,

    /// <summary>It is gone, the weapon comes back as soon as the arm is free.</summary>
    Thrown,
}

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
    /// <summary>After a quick throw, until the weapon is taken up again.</summary>
    private const float QuickReturnSeconds = 0.3f;
    private const float CrouchSpreadFactor = 0.7f;

    public const int FirstGrenadeSlot = 4;
    public const int LastSlot = 7;

    /// <summary>Freely chosen weapons with full ammunition.</summary>
    public static void Equip(ref PlayerState state, WeaponCatalog weapons, byte primary, byte secondary, byte melee = byte.MaxValue)
    {
        Clear(ref state, weapons);
        state.Primary = Full(weapons, weapons.Fitting(primary, 1));
        state.Secondary = Full(weapons, weapons.Fitting(secondary, 2));
        state.Melee = Full(weapons, weapons.Fitting(melee, 3));
        HoldBest(ref state, weapons);
        state.ShieldRaised = ShieldHandling.Of(state, weapons) is null ? 0 : 1;
    }

    /// <summary>Takes away everything except the weapon for close combat.</summary>
    public static void Clear(ref PlayerState state, WeaponCatalog weapons)
    {
        for (int slot = 1; slot <= LastSlot; slot++)
        {
            SlotOf(ref state, slot) = WeaponSlot.None;
        }

        state.Melee = Full(weapons, weapons.Fitting(byte.MaxValue, 3));
        Hold(ref state, 3);
        state.HandSlot = 3;
        (state.Zoomed, state.AimShare) = (false, 0);
        (state.ShieldRaised, state.ShieldLowered) = (0, false);
    }

    /// <summary>
    /// Puts a weapon into its slot and into the hands. Grenades are added to those already carried and stay in the pocket.
    /// Returns what was in the slot before, or null if there is no room.
    /// </summary>
    public static WeaponSlot? Give(ref PlayerState state, WeaponCatalog weapons, byte number, WeaponSlot? content = null)
    {
        Weapon weapon = weapons[number];
        if (weapon.IsThrown && content is WeaponSlot found)
        {
            return TakeBack(ref state, weapons, weapon, found);
        }

        if (!weapon.IsGrenade)
        {
            WeaponSlot before = state.SlotAt(weapon.Slot);
            SlotOf(ref state, weapon.Slot) = content ?? Full(weapons, number);
            if (ShieldHandling.Of(state, weapons) is null)
            {
                Hold(ref state, (byte)weapon.Slot);
            }
            else
            {
                HoldBest(ref state, weapons);
            }

            return before;
        }

        int free = 0;
        for (int slot = LastSlot; slot >= FirstGrenadeSlot; slot--)
        {
            WeaponSlot current = state.SlotAt(slot);
            if (current.Weapon == number)
            {
                if (current.Magazine >= weapon.Magazine)
                {
                    return null;
                }

                SlotOf(ref state, slot) = current with { Magazine = (short)(current.Magazine + 1) };
                return WeaponSlot.None;
            }

            free = current.IsEmpty ? slot : free;
        }

        if (free == 0)
        {
            return null;
        }

        SlotOf(ref state, free) = new WeaponSlot(number, 1, 0);
        return WeaponSlot.None;
    }

    /// <summary>Knives that were lying around go to those already carried or replace the usual knife, but nothing the player has chosen.</summary>
    private static WeaponSlot? TakeBack(ref PlayerState state, WeaponCatalog weapons, Weapon weapon, WeaponSlot found)
    {
        bool more = state.Melee.Weapon == found.Weapon;
        if (more ? state.Melee.Magazine >= weapon.Magazine : !state.Melee.IsEmpty && !weapons[state.Melee.Weapon].Default)
        {
            return null;
        }

        state.Melee = found with { Magazine = (short)Math.Min(weapon.Magazine, found.Magazine + (more ? state.Melee.Magazine : 0)), Reserve = 0 };
        if (!more && state.ActiveSlot == 3)
        {
            Hold(ref state, 3);
        }

        return WeaponSlot.None;
    }

    /// <summary>Removes a weapon and takes the next best one into the hands.</summary>
    public static WeaponSlot Take(ref PlayerState state, WeaponCatalog weapons, int slot)
    {
        WeaponSlot content = state.SlotAt(slot);
        SlotOf(ref state, slot) = WeaponSlot.None;
        if (state.ActiveSlot == slot)
        {
            HoldBest(ref state, weapons);
        }

        return content;
    }

    /// <summary>Full magazines and reserves for everything that shoots.</summary>
    public static void Refill(ref PlayerState state, WeaponCatalog weapons)
    {
        for (int slot = 1; slot < FirstGrenadeSlot; slot++)
        {
            WeaponSlot content = state.SlotAt(slot);
            if (!content.IsEmpty)
            {
                SlotOf(ref state, slot) = Full(weapons, content.Weapon) with { Mode = content.Mode };
            }
        }

        state.ReloadTicks = 0;
    }

    private static void HoldBest(ref PlayerState state, WeaponCatalog weapons)
    {
        // A shield is only a weapon if there is nothing else to shoot with.
        bool shield = ShieldHandling.Of(state, weapons) is not null;
        byte best = !state.Primary.IsEmpty && !shield ? (byte)1 : CanHold(state, weapons, 2) ? (byte)2 : shield ? (byte)1 : (byte)3;
        Hold(ref state, best);
    }

    /// <summary>False for an empty slot, and beside a shield for everything that needs both hands.</summary>
    public static bool CanHold(in PlayerState state, WeaponCatalog weapons, int slot) =>
        !state.SlotAt(slot).IsEmpty && (ShieldHandling.Of(state, weapons) is null || ShieldHandling.FitsBeside(weapons[state.SlotAt(slot).Weapon]));

    private static void Hold(ref PlayerState state, byte slot)
    {
        state.ActiveSlot = slot;
        state.CooldownTicks = 0;
        state.ReloadTicks = 0;
        state.AimShare = 0;
        Recoil.ChangeWeapon(ref state);
        state.BurstLeft = 0;
        state.SpinTicks = 0;
        state.QuickThrow = QuickThrow.None;
    }

    /// <summary>Changes with the usual time. The empty pocket of a kind that was used up does not stay behind.</summary>
    private static void SwitchTo(ref PlayerState state, byte slot, int tickRate)
    {
        if (state.ActiveSlot >= FirstGrenadeSlot && state.Active.Magazine == 0)
        {
            SlotOf(ref state, state.ActiveSlot) = WeaponSlot.None;
        }

        state.ActiveSlot = slot;
        state.CooldownTicks = (ushort)MathF.Ceiling(SwitchSeconds * tickRate);
        state.ReloadTicks = 0;
        state.AimShare = 0;
        Recoil.ChangeWeapon(ref state);
        state.BurstLeft = 0;
        state.SpinTicks = 0;
    }

    /// <summary>Slot of the grenade the quick throw takes: the kind chosen last, or the first one if there is none of it. 0 without any.</summary>
    public static int GrenadeToThrow(in PlayerState state)
    {
        int first = 0;
        for (int slot = LastSlot; slot >= FirstGrenadeSlot; slot--)
        {
            WeaponSlot content = state.SlotAt(slot);
            if (content.IsEmpty || content.Magazine <= 0)
            {
                continue;
            }

            if (content.Weapon == state.ChosenGrenade)
            {
                return slot;
            }

            first = slot;
        }

        return first;
    }

    private static void StepQuickThrow(ref PlayerState state, in PlayerInput input, WeaponCatalog weapons, int tickRate)
    {
        bool pressed = input.Buttons.HasFlag(InputButtons.ThrowGrenade);
        bool starts = pressed && !state.ThrowKeyHeld && !state.Frozen && state.QuickThrow != QuickThrow.Drawing;
        state.ThrowKeyHeld = pressed;
        if (starts && GrenadeToThrow(state) is > 0 and int slot && CanHold(state, weapons, slot))
        {
            state.QuickThrow = QuickThrow.Drawing;
            state.HandSlot = state.ActiveSlot < FirstGrenadeSlot ? state.ActiveSlot : state.HandSlot;
            if (slot != state.ActiveSlot)
            {
                SwitchTo(ref state, (byte)slot, tickRate);
            }
        }
        else if (state.QuickThrow == QuickThrow.Thrown && state.CooldownTicks == 0)
        {
            state.QuickThrow = QuickThrow.None;
            if (CanHold(state, weapons, state.HandSlot))
            {
                SwitchTo(ref state, state.HandSlot, tickRate);
            }
        }
    }

    /// <summary>Call once per input, after the movement. Returns the shot fired in this tick, if any.</summary>
    public static Shot? Step(ref PlayerState state, in PlayerInput input, WeaponCatalog weapons, MovementSettings movement, int tickRate)
    {
        if (!state.Effects.Unarmed)
        {
            return StepArmed(ref state, input, weapons, movement, tickRate);
        }

        // A throw that has begun is given up, and the weapon from before comes back.
        state.BurstLeft = 0;
        state.QuickThrow = state.QuickThrow == QuickThrow.Drawing ? QuickThrow.Thrown : state.QuickThrow;
        const InputButtons hands = InputButtons.Fire | InputButtons.Zoom | InputButtons.Reload | InputButtons.FireMode | InputButtons.ThrowGrenade;
        return StepArmed(ref state, input with { Buttons = input.Buttons & ~hands, Slot = 0 }, weapons, movement, tickRate);
    }

    private static Shot? StepArmed(ref PlayerState state, in PlayerInput input, WeaponCatalog weapons, MovementSettings movement, int tickRate)
    {
        if (state.CooldownTicks > 0)
        {
            state.CooldownTicks--;
        }

        StepQuickThrow(ref state, input, weapons, tickRate);
        if (state.CooldownTicks == 0 && state.ActiveSlot >= FirstGrenadeSlot && state.Active.Magazine == 0)
        {
            // The last grenade of this kind is gone.
            SlotOf(ref state, state.ActiveSlot) = WeaponSlot.None;
            HoldBest(ref state, weapons);
        }

        if (state.CooldownTicks == 0 && !state.Melee.IsEmpty && state.Melee.Magazine == 0 && weapons[state.Melee.Weapon].IsThrown)
        {
            // All are thrown. Nobody stands there without a blade.
            state.Melee = Full(weapons, weapons.Fitting(byte.MaxValue, 3));
            if (state.ActiveSlot == 3)
            {
                Hold(ref state, 3);
            }
        }

        if (input.Slot is >= 1 and <= LastSlot && input.Slot != state.ActiveSlot && CanHold(state, weapons, input.Slot))
        {
            // Whoever takes something else into the hands does not want to throw any more.
            state.QuickThrow = QuickThrow.None;
            SwitchTo(ref state, input.Slot, tickRate);
        }

        if (state.ActiveSlot < FirstGrenadeSlot)
        {
            state.HandSlot = state.ActiveSlot;
        }
        else if (state.QuickThrow == QuickThrow.None)
        {
            state.ChosenGrenade = state.Active.Weapon;
        }

        ShieldHandling.Step(ref state, input, weapons, tickRate);
        ref WeaponSlot slot = ref SlotOf(ref state, state.ActiveSlot);
        Weapon weapon = weapons[slot.Weapon];
        if (HasOneRound(state, weapon, movement) && slot.Magazine > 1)
        {
            // Nothing is lost, the rest only has to be loaded again.
            slot.Reserve = (short)Math.Min(short.MaxValue, slot.Reserve + slot.Magazine - 1);
            slot.Magazine = 1;
        }

        if (movement.EndlessAmmo && Shoots(weapon))
        {
            slot.Reserve = Math.Max(slot.Reserve, Math.Max(weapon.FullReserve, (short)weapon.Magazine));
        }

        if (NeverReloads(state, weapon, movement))
        {
            LoadAtOnce(ref slot, weapon);
            state.ReloadTicks = 0;
        }

        UpdateReload(ref state, ref slot, weapon, input, tickRate, movement);
        UpdateAim(ref state, weapon, input, tickRate);
        Recoil.Step(ref state, weapon, tickRate);
        bool changesMode = input.Buttons.HasFlag(InputButtons.FireMode);
        if (changesMode && !state.FireModeHeld && state.BurstLeft == 0)
        {
            slot.Mode = (byte)((slot.Mode + 1) % weapon.ModeCount);
        }

        state.FireModeHeld = changesMode;
        FireMode mode = FireModeOf(state, weapon);
        bool trigger = input.Buttons.HasFlag(InputButtons.Fire) && !state.Frozen;
        bool pulled = trigger && (mode == FireMode.Automatic || !state.TriggerHeld);
        state.TriggerHeld = trigger;
        if (state.QuickThrow != QuickThrow.None)
        {
            // The key for firing belongs to the weapon again as soon as it is back.
            pulled = state.QuickThrow == QuickThrow.Drawing && !state.Frozen && state.CooldownTicks == 0;
        }

        if (state.Frozen || state.ReloadTicks > 0 || slot.Magazine == 0)
        {
            state.BurstLeft = 0;
        }

        if (weapon.SpinUpSeconds > 0)
        {
            int needed = weapon.SpinUpTicks(tickRate);
            bool turning = trigger && state.ReloadTicks == 0 && slot.Magazine > 0;
            state.SpinTicks = (ushort)Math.Clamp(state.SpinTicks + (turning ? 1 : -1), 0, needed);
            pulled &= state.SpinTicks == needed;
        }

        // Once started, a burst runs on even if the trigger is released.
        pulled |= state.BurstLeft > 0;
        if (!pulled || state.CooldownTicks > 0 || state.ReloadTicks > 0 || (weapon.Magazine > 0 && slot.Magazine == 0))
        {
            // Semi-automatic: a click that came slightly too early still counts once the weapon is ready.
            if (pulled && mode != FireMode.Automatic && state.CooldownTicks > 0 && state.BurstLeft == 0)
            {
                state.TriggerHeld = false;
            }

            return null;
        }

        Vector2 recoil = state.RecoilOffset;
        var shot = new Shot(
            slot.Weapon, state.EyePosition, input.Yaw + recoil.X, Math.Clamp(input.Pitch + recoil.Y, -PlayerInput.MaxPitch, PlayerInput.MaxPitch),
            SpreadOf(state, weapon, movement) * ShieldHandling.SpreadFactor(state, weapons), (input.Sequence * 2654435761u) ^ 0x5A5A5A5A);
        state.BurstLeft = (byte)((state.BurstLeft > 0 ? state.BurstLeft : mode == FireMode.Burst ? weapon.Burst : 1) - 1);
        state.CooldownTicks = (ushort)(state.BurstLeft > 0 ? weapon.BurstIntervalTicks(tickRate) : weapon.FireIntervalTicks(tickRate));
        Recoil.Kick(ref state, weapon, shot.Seed, mode == FireMode.Automatic || state.BurstLeft > 0, tickRate);
        if (weapon.Magazine > 0)
        {
            slot.Magazine--;
        }

        if (NeverReloads(state, weapon, movement))
        {
            LoadAtOnce(ref slot, weapon);
        }

        if (state.QuickThrow == QuickThrow.Drawing)
        {
            state.QuickThrow = QuickThrow.Thrown;
            state.CooldownTicks = (ushort)MathF.Ceiling(QuickReturnSeconds * tickRate);
        }

        return shot;
    }

    /// <summary>Id of the grenade the next shot fires, or null for the usual shot.</summary>
    public static string? LoadOf(in PlayerState state, Weapon weapon) =>
        weapon.Projectile is { } launcher && state.Active.Mode > 0 && state.Active.Mode <= launcher.Loads.Count ? launcher.Loads[state.Active.Mode - 1] : null;

    /// <summary>What the next pull of the trigger does.</summary>
    public static FireMode FireModeOf(in PlayerState state, Weapon weapon) => weapon.Modes[Math.Min(state.Active.Mode, weapon.Modes.Count - 1)];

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
            // Over the sights both get better, but running stays running.
            float aimed = weapon.CanAim ? 1 - (state.AimShare * (1 - weapon.AimSpreadFactor)) : 1;
            float standing = state.Zoomed ? weapon.ZoomSpread : (weapon.SpreadStanding + Recoil.BloomOf(state, weapon)) * aimed;
            degrees = standing + ((MathF.Max(standing, weapon.SpreadRunning * (1 + aimed) / 2) - standing) * running);
            if (state.Crouching)
            {
                degrees *= CrouchSpreadFactor;
            }
        }

        if (weapon.Magazine > 0 && !weapon.IsThrown && !weapon.IsGrenade)
        {
            degrees += state.Effects.Spread;
        }

        return MathF.Max(0, degrees) * MathF.PI / 180f;
    }

    public static float SpeedFactor(in PlayerState state, WeaponCatalog weapons)
    {
        Weapon weapon = weapons[state.Active.Weapon];
        return weapon.SpeedFactor * ShieldHandling.SpeedFactor(state, weapons) * (state.Zoomed ? weapon.ZoomSpeedFactor : weapon.CanAim ? 1 - (state.AimShare * (1 - weapon.AimSpeedFactor)) : 1);
    }

    /// <summary>Raises the weapon to the eye and lowers it again. A scope can only be used when it is there.</summary>
    private static void UpdateAim(ref PlayerState state, Weapon weapon, in PlayerInput input, int tickRate)
    {
        bool wanted = (weapon.HasZoom || weapon.CanAim) && input.Buttons.HasFlag(InputButtons.Zoom) && state.ReloadTicks == 0 && state.ShieldRaised <= 0;
        float step = 1 / MathF.Max(1, weapon.AimSeconds * tickRate);
        state.AimShare = Math.Clamp(state.AimShare + (wanted ? step : -step), 0, 1);
        state.Zoomed = weapon.HasZoom && wanted && state.AimShare >= 1;
    }

    /// <summary>How long a weapon with these rounds left takes under the rules of the match.</summary>
    public static int ReloadTicksOf(Weapon weapon, int left, MovementSettings rules, int tickRate) =>
        (int)MathF.Ceiling(weapon.ReloadSeconds * rules.ReloadTime * (rules.TacticalReload > 0 && left == 0 && DropsMagazine(weapon) ? 1 + rules.TacticalReload : 1) * tickRate);

    /// <summary>Whatever takes single rounds keeps those that are still inside.</summary>
    private static bool DropsMagazine(Weapon weapon) => weapon.ReloadStyle is ReloadStyle.Magazine or ReloadStyle.Belt;

    private static bool HasMagazine(Weapon weapon) => weapon.Magazine > 1 && Shoots(weapon);

    private static bool Shoots(Weapon weapon) => weapon.Magazine > 0 && !weapon.IsThrown && !weapon.IsGrenade;

    /// <summary>Somebody can have only one round because of an effect or because of the rule.</summary>
    private static bool HasOneRound(in PlayerState state, Weapon weapon, MovementSettings rules) =>
        (state.Effects.SingleShot || rules.Reloading == ReloadRule.OneRound) && HasMagazine(weapon);

    /// <summary>An effect that leaves only one shot is stronger than the rule, otherwise nobody would notice it.</summary>
    private static bool NeverReloads(in PlayerState state, Weapon weapon, MovementSettings rules) =>
        rules.Reloading == ReloadRule.Never && Shoots(weapon) && !HasOneRound(state, weapon, rules);

    private static void LoadAtOnce(ref WeaponSlot slot, Weapon weapon)
    {
        short amount = (short)Math.Clamp(weapon.Magazine - slot.Magazine, 0, slot.Reserve);
        slot.Magazine += amount;
        slot.Reserve -= amount;
    }

    private static void UpdateReload(ref PlayerState state, ref WeaponSlot slot, Weapon weapon, in PlayerInput input, int tickRate, MovementSettings rules)
    {
        int size = HasOneRound(state, weapon, rules) ? 1 : weapon.Magazine;
        bool loses = rules.TacticalReload > 0 && DropsMagazine(weapon);
        if (state.ReloadTicks > 0)
        {
            if (--state.ReloadTicks == 0)
            {
                if (loses)
                {
                    slot.Magazine = 0;
                }

                short amount = (short)Math.Min(size - slot.Magazine, slot.Reserve);
                slot.Magazine += amount;
                slot.Reserve -= amount;
            }

            return;
        }

        bool wanted = input.Buttons.HasFlag(InputButtons.Reload) || (slot.Magazine == 0 && !state.ReloadWaits);
        if (wanted && state.CooldownTicks == 0 && slot.Magazine < size && slot.Reserve > (loses ? slot.Magazine : 0))
        {
            // A last magazine with fewer rounds than the one in the weapon stays in the pouch.
            state.ReloadTicks = (ushort)ReloadTicksOf(weapon, slot.Magazine, rules, tickRate);
        }
    }

    private static ref WeaponSlot SlotOf(ref PlayerState state, int slot)
    {
        switch (slot)
        {
            case 1:
                return ref state.Primary;
            case 2:
                return ref state.Secondary;
            case 4:
                return ref state.Grenade1;
            case 5:
                return ref state.Grenade2;
            case 6:
                return ref state.Grenade3;
            case 7:
                return ref state.Grenade4;
            default:
                return ref state.Melee;
        }
    }

    private static WeaponSlot Full(WeaponCatalog weapons, byte number) =>
        new(number, (short)weapons[number].Magazine, weapons[number].FullReserve);
}
