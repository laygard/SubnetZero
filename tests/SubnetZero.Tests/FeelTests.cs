using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Tests;

/// <summary>Recoil, fire modes and aiming, alone and between client and server.</summary>
internal static class FeelTests
{
    private const int TickRate = 64;
    private static readonly MovementSettings m_Movement = new();
    private static readonly WeaponCatalog m_Weapons = TestMatch.BaseContent.Weapons;

    [Test]
    public static void EveryFirearmKicksHoldsAndReturnsSmoothly()
    {
        ModContent content = ModContent.LoadFolders([TestMatch.ModsFolder], ["fun"]);
        foreach (Weapon weapon in content.Weapons.All.Where(weapon => !weapon.IsGrenade && weapon.Shield is null && weapon.Slot != 3 && !weapon.Harmless))
        {
            PlayerState state = Armed(weapon, content.Weapons);
            // The trigger is released at once, a burst runs on by itself.
            List<Vector2> way = [];
            for (int i = 0; i < TickRate * 4; i++)
            {
                bool pulls = i < TickRate && state.Active.Magazine == weapon.Magazine;
                Step(ref state, pulls ? InputButtons.Fire : InputButtons.None, i, content.Weapons);
                way.Add(state.RecoilOffset * (180 / MathF.PI));
            }

            float least = weapon.Look == ShotLook.Flame ? 0.4f : weapon.Class switch
            {
                WeaponClass.Pistol => 1,
                WeaponClass.Shotgun => 2.8f,
                WeaponClass.Sniper => 2.4f,
                WeaponClass.Special => 1.2f,
                _ => 0.7f,
            };
            int first = way.FindIndex(offset => offset.Y > 0);
            float peak = way.Max(offset => offset.Length());
            int top = way.FindIndex(offset => offset.Length() > peak * 0.95f);
            Check.That(first >= 0 && way[first + 3].Length() >= least * 0.8f, $"{weapon.Id}: only {way[Math.Max(first, 0) + 3].Length():F2} degrees after the first shot");
            Check.That(weapon.Modes[0] == FireMode.Burst || top - first <= 4, $"{weapon.Id}: the kick needs {top - first} ticks");
            Check.That(way[top + 3].Length() > peak * 0.9f, $"{weapon.Id}: nothing holds it");
            float jump = Enumerable.Range(top, way.Count - top - 1).Max(i => way[i].Length() - way[i + 1].Length());
            Check.That(jump < peak * 0.17f, $"{weapon.Id}: returns {jump:F2} of {peak:F2} degrees in one tick");
            Check.That(way[top + (TickRate / 6)].Length() > peak * 0.3f, $"{weapon.Id}: snaps back");
            Check.That(way[^1] == Vector2.Zero && way[Math.Min(way.Count - 1, top + (TickRate * 3 / 2))].Length() < peak * 0.1f, $"{weapon.Id}: comes back to the start");
        }
    }

    [Test]
    public static void ShotsGoWhereTheViewPoints()
    {
        PlayerState state = Armed("base:rifle_heavy");
        var ways = new HashSet<float>();
        for (int i = 0; i < 200; i++)
        {
            PlayerState before = state;
            Recoil.Step(ref before, m_Weapons[state.Primary.Weapon], TickRate);
            if (Step(ref state, InputButtons.Fire, i, yaw: 0.4f, pitch: -0.2f) is Shot shot)
            {
                Check.That(shot.Yaw == 0.4f + before.RecoilOffset.X && shot.Pitch == -0.2f + before.RecoilOffset.Y, "the shot follows the view");
                ways.Add(shot.Yaw);
            }
        }

        Check.That(ways.Count > 15, "never twice the same way");
    }

    [Test]
    public static void ThePatternStaysRecognizable()
    {
        // Averaged over many bursts the random part disappears, and a single burst stays close to the pattern.
        Weapon weapon = m_Weapons[m_Weapons.NumberOf("base:rifle_allround")];
        var sums = new Vector2[12];
        const int bursts = 60;
        for (int burst = 0; burst < bursts; burst++)
        {
            PlayerState state = Armed(weapon.Id);
            int shots = 0;
            for (int i = 0; shots < sums.Length; i++)
            {
                if (Step(ref state, InputButtons.Fire, (burst * 1000) + i) is Shot)
                {
                    shots++;
                    Vector2 off = (state.RecoilGoal - weapon.RecoilAt(shots)) * (180 / MathF.PI);
                    Check.That(off.Length() < 1.2f, $"{off} degrees off after {shots} shots");
                    sums[shots - 1] += off;
                }
            }
        }

        Check.That(sums.All(sum => (sum / bursts).Length() < 0.12f), "random in both directions");
    }

    [Test]
    public static void LongBurstsGetLessAccurateAndCalmDown()
    {
        PlayerState state = Armed("base:rifle_allround");
        state.OnGround = true;
        Weapon weapon = m_Weapons[state.Primary.Weapon];
        float calm = WeaponHandling.SpreadOf(state, weapon, m_Movement);
        var spread = new List<float>();
        for (int i = 0; i < 100; i++)
        {
            if (Step(ref state, InputButtons.Fire, i) is Shot shot)
            {
                spread.Add(shot.Spread);
            }
        }

        Check.That(spread[0] == calm && spread[1] == calm, "the first shots are as accurate as ever");
        Check.That(spread[8] > calm * 2 && spread.Zip(spread.Skip(1)).All(pair => pair.Second >= pair.First), "then it grows");
        Check.That(spread[^1] <= calm + (weapon.MostBloom * MathF.PI / 180) + 0.0001f, "up to a limit");
        Run(ref state, InputButtons.None, 64);
        Check.That(WeaponHandling.SpreadOf(state, weapon, m_Movement) == calm, "calm again");
    }

    [Test]
    public static void TheKeyGoesThroughTheFireModes()
    {
        PlayerState state = Armed("base:smg_compact");
        Weapon weapon = m_Weapons[state.Primary.Weapon];
        Check.That(weapon.Modes.SequenceEqual([FireMode.Automatic, FireMode.Burst, FireMode.Single]), "three of them");
        Check.That(Run(ref state, InputButtons.Fire, 40) > 5, "automatic at first");
        Run(ref state, InputButtons.None, 20);
        // Held for a while it still counts once.
        Run(ref state, InputButtons.FireMode, 30);
        Check.That(WeaponHandling.FireModeOf(state, weapon) == FireMode.Burst && Run(ref state, InputButtons.Fire, 60) == 3, "three shots");
        Run(ref state, InputButtons.None, 5);
        Run(ref state, InputButtons.FireMode, 2);
        Check.That(WeaponHandling.FireModeOf(state, weapon) == FireMode.Single && Run(ref state, InputButtons.Fire, 60) == 1, "one shot");
        Run(ref state, InputButtons.None, 60, slot: 2);
        Run(ref state, InputButtons.None, 60, slot: 1);
        Check.That(WeaponHandling.FireModeOf(state, weapon) == FireMode.Single, "every weapon remembers its own");
        WeaponHandling.Refill(ref state, m_Weapons);
        WeaponSlot dropped = WeaponHandling.Take(ref state, m_Weapons, 1);
        PlayerState other = Armed("base:rifle_heavy");
        WeaponHandling.Give(ref other, m_Weapons, dropped.Weapon, dropped);
        Check.That(WeaponHandling.FireModeOf(other, weapon) == FireMode.Single, "also in other hands");
        Run(ref other, InputButtons.FireMode, 2);
        Check.That(WeaponHandling.FireModeOf(other, weapon) == FireMode.Automatic, "and around again");

        state = Armed("base:shotgun_pump");
        Run(ref state, InputButtons.FireMode, 2);
        Check.That(WeaponHandling.FireModeOf(state, m_Weapons[state.Primary.Weapon]) == FireMode.Single, "nothing to change");
    }

    [Test]
    public static void AimingTakesTimeAndHelps()
    {
        PlayerState state = Armed("base:rifle_allround");
        state.OnGround = true;
        Weapon weapon = m_Weapons[state.Primary.Weapon];
        float hip = WeaponHandling.SpreadOf(state, weapon, m_Movement);
        float fast = WeaponHandling.SpeedFactor(state, m_Weapons);
        Run(ref state, InputButtons.Zoom, 4);
        Check.That(state.AimShare is > 0 and < 1 && WeaponHandling.SpreadOf(state, weapon, m_Movement) < hip, "on the way");
        Run(ref state, InputButtons.Zoom, 20);
        Check.That(state.AimShare == 1 && !state.Zoomed, "there, without a scope");
        Check.Near(WeaponHandling.SpreadOf(state, weapon, m_Movement), hip * weapon.AimSpreadFactor, 0.0001f, "spread");
        Check.That(WeaponHandling.SpeedFactor(state, m_Weapons) < fast * 0.8f, "slower");
        Step(ref state, InputButtons.Fire | InputButtons.Zoom, 1);
        Run(ref state, InputButtons.Reload | InputButtons.Zoom, 40);
        Check.That(state.AimShare == 0 && state.ReloadTicks > 0, "not while reloading");

        state = Armed("base:sniper_heavy");
        Run(ref state, InputButtons.Zoom, 3);
        Check.That(!state.Zoomed && state.AimShare > 0, "a scope has to come to the eye first");
        Run(ref state, InputButtons.Zoom, 20);
        Check.That(state.Zoomed, "then it magnifies");
        Run(ref state, InputButtons.None, 1);
        Check.That(!state.Zoomed, "and ends at once");
        Check.That(m_Weapons.All.Where(other => other.IsGrenade || other.Class == WeaponClass.Melee).All(other => !other.CanAim), "not for grenades and close combat");
    }

    [Test]
    public static void EveryScopeHasAGlassAndEveryRedDotToo()
    {
        foreach (Weapon weapon in m_Weapons.All.Where(weapon => weapon.HasZoom))
        {
            Check.That(weapon.HasLens && !weapon.CanAim, $"{weapon.Id}: the scope has no glass, so it would still fill the screen");
        }

        foreach (Weapon weapon in m_Weapons.All.Where(weapon => weapon.Aim is { Lens: not null } && !weapon.HasZoom))
        {
            Check.That(!weapon.HasLens && weapon.CanAim && weapon.Aim!.Dot, $"{weapon.Id}: a glass that shows neither a larger picture nor a dot");
        }

        Weapon scoped = m_Weapons.All.First(weapon => weapon.HasLens);
        Check.That(!(scoped with { Aim = null }).HasLens, "without a glass a scope fills the screen, as in older mods");
    }

    [Test]
    public static void ClientAndServerAgreeAboutRecoilModesAndAiming()
    {
        using var match = new TestMatch(TestMatch.Defaults);
        TestPlayer a = match.Join("A");
        ((IScriptWorld)match.Server).Players[0].Give("base:smg_compact");
        match.RunUntil(() => a.Client.ActiveWeapon.Id == "base:smg_compact", 1, "in the hands");
        match.Run(0.5);
        a.Predicted.Clear();
        a.Shots.Clear();
        foreach (InputButtons buttons in new[] { InputButtons.Fire, InputButtons.None, InputButtons.FireMode, InputButtons.Fire | InputButtons.Zoom, InputButtons.Zoom, InputButtons.Fire | InputButtons.Forward, InputButtons.FireMode | InputButtons.Zoom, InputButtons.Fire, InputButtons.None })
        {
            a.Buttons = buttons;
            match.Run(0.3);
        }

        match.Run(0.5);
        List<Shot> confirmed = a.Shots.Where(item => item.ShooterId == a.Client.Session.PlayerId).Select(item => item.Shot).ToList();
        Check.That(confirmed.Count >= 7, $"{confirmed.Count} shots");
        Check.That(confirmed.SequenceEqual(a.Predicted), "every shot is the same on both sides");
        Check.That(a.Client.ActiveFireMode == FireMode.Single && a.Client.HasFireModes, "the client knows the mode");
        Check.That(a.Client.State.RecoilOffset == Vector2.Zero, "calm again");
        Check.That(a.Client.LargestCorrection < 0.001f, $"the speed while aiming is predicted, {a.Client.LargestCorrection} m");
    }


    private static PlayerState Armed(string id) => Armed(m_Weapons[m_Weapons.NumberOf(id)], m_Weapons);

    private static PlayerState Armed(Weapon weapon, WeaponCatalog weapons)
    {
        PlayerState state = new() { Modifiers = MovementModifiers.None };
        WeaponHandling.Equip(ref state, weapons, byte.MaxValue, byte.MaxValue);
        WeaponHandling.Give(ref state, weapons, weapons.NumberOf(weapon.Id));
        return state;
    }

    private static Shot? Step(ref PlayerState state, InputButtons buttons, int sequence, WeaponCatalog? weapons = null, float yaw = 0, float pitch = 0, byte slot = 0) =>
        WeaponHandling.Step(ref state, new PlayerInput((uint)sequence, buttons, yaw, pitch, 0, slot), weapons ?? m_Weapons, m_Movement, TickRate);

    private static int Run(ref PlayerState state, InputButtons buttons, int ticks, byte slot = 0)
    {
        int shots = 0;
        for (int i = 0; i < ticks; i++)
        {
            shots += Step(ref state, buttons, i, slot: slot) is null ? 0 : 1;
        }

        return shots;
    }
}
