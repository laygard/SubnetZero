using System.Linq;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>The rule "endless_ammo".</summary>
internal static class AmmoTests
{
    private static readonly WeaponCatalog m_Weapons = TestMatch.BaseContent.Weapons;

    [Test]
    public static void EndlessAmmoNeverRunsOut()
    {
        foreach (Weapon weapon in m_Weapons.All.Where(weapon => weapon.Magazine > 0 && !weapon.IsGrenade && !weapon.IsThrown))
        {
            (int usual, _) = Fire(weapon, AmmoRule.Usual);
            (int endless, int reloads) = Fire(weapon, AmmoRule.EndlessReserve);
            (int free, int none) = Fire(weapon, AmmoRule.NoReload);
            int carried = weapon.Magazine + weapon.Reserve;
            Check.That(usual == carried && endless > carried && reloads > 0, $"{weapon.Id}: {usual} of {carried}, then {endless}");
            Check.That(weapon.Magazine == 1 ? none > 0 : none == 0 && free >= endless, $"{weapon.Id}: {free} without reloading, {none} reloads");
        }
    }

    [Test]
    public static void ASingleShotStaysASingleShot()
    {
        Weapon weapon = m_Weapons.All.First(weapon => weapon.Id == "base:rifle_allround");
        (int shots, int reloads) = Fire(weapon, AmmoRule.NoReload, EffectValues.None with { SingleShot = true }, 20);
        Check.That(shots > 2 && reloads >= shots - 1, $"{shots} shots, {reloads} reloads");
    }

    [Test]
    public static void GrenadesStayLimited()
    {
        Weapon grenade = m_Weapons.All.First(weapon => weapon.Id == "base:grenade_frag");
        (int thrown, _) = Fire(grenade, AmmoRule.NoReload, null, 20);
        Check.That(thrown == 1, $"{thrown}");
    }

    [Test]
    public static void PlayersLearnTheRule()
    {
        using var match = new TestMatch(TestMatch.Defaults with { EndlessAmmo = AmmoRule.NoReload });
        TestPlayer anna = match.Join("Anna");
        int before = anna.Client.State.Active.Magazine;
        anna.Buttons = InputButtons.Fire;
        match.Run(2);
        Check.That(anna.Predicted.Count > 0 && before > 0 && anna.Client.State.Active.Magazine == before, $"{anna.Client.State.Active.Magazine} of {before}");
    }

    private static (int Shots, int Reloads) Fire(Weapon weapon, AmmoRule rule, EffectValues? effects = null, double seconds = 400)
    {
        const int rate = 64;
        PlayerState state = new() { Modifiers = MovementModifiers.None, Effects = effects ?? EffectValues.None, OnGround = true };
        WeaponHandling.Clear(ref state, m_Weapons);
        byte number = (byte)m_Weapons.All.ToList().IndexOf(weapon);
        WeaponHandling.Give(ref state, m_Weapons, number);
        var rules = new MovementSettings { Ammo = rule };
        (int shots, int reloads, int last) = (0, 0, 0);
        for (uint i = 1; i < seconds * rate; i++)
        {
            // Half-automatic weapons want a new pull every time.
            InputButtons buttons = WeaponHandling.FireModeOf(state, weapon) == FireMode.Automatic || i % 2 == 0 ? InputButtons.Fire : InputButtons.None;
            shots += WeaponHandling.Step(ref state, new PlayerInput(i, buttons, 0, 0, 0, (byte)weapon.Slot, 0), m_Weapons, rules, rate)?.Weapon == number ? 1 : 0;
            reloads += state.ReloadTicks > 0 && last == 0 ? 1 : 0;
            last = state.ReloadTicks;
        }

        return (shots, reloads);
    }
}
