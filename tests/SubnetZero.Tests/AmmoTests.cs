using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;

namespace SubnetZero.Tests;

/// <summary>The rules "endless_ammo" and "reloading".</summary>
internal static class AmmoTests
{
    private static readonly WeaponCatalog m_Weapons = TestMatch.BaseContent.Weapons;

    private static IEnumerable<Weapon> Firearms => m_Weapons.All.Where(weapon => weapon.Magazine > 0 && !weapon.IsGrenade && !weapon.IsThrown);

    [Test]
    public static void EndlessAmmoNeverRunsOut()
    {
        foreach (Weapon weapon in Firearms)
        {
            int carried = weapon.Magazine + weapon.Reserve;
            (int usual, _) = Fire(weapon, new MovementSettings());
            (int endless, int reloads) = Fire(weapon, new MovementSettings { EndlessAmmo = true });
            Check.That(usual == carried && endless > carried && reloads > 0, $"{weapon.Id}: {usual} of {carried}, then {endless} with {reloads} reloads");
        }
    }

    [Test]
    public static void WithoutReloadingTheWholeReserveIsFired()
    {
        foreach (Weapon weapon in Firearms)
        {
            int carried = weapon.Magazine + weapon.Reserve;
            (int shots, int reloads) = Fire(weapon, new MovementSettings { Reloading = ReloadRule.Never });
            Check.That(shots == carried && reloads == 0, $"{weapon.Id}: {shots} of {carried}, {reloads} reloads");
            (int endless, reloads) = Fire(weapon, new MovementSettings { Reloading = ReloadRule.Never, EndlessAmmo = true });
            Check.That(endless > carried && reloads == 0, $"{weapon.Id}: {endless} endless, {reloads} reloads");
        }
    }

    [Test]
    public static void OneRoundMeansAReloadAfterEveryShot()
    {
        foreach (Weapon weapon in Firearms)
        {
            int carried = weapon.Magazine + weapon.Reserve;
            (int shots, int reloads) = Fire(weapon, new MovementSettings { Reloading = ReloadRule.OneRound }, seconds: 5000);
            Check.That(shots == carried && reloads == carried - 1, $"{weapon.Id}: {shots} of {carried}, {reloads} reloads");
        }
    }

    /// <summary>The effect of a power-up or of the Watcher counts even where nobody has to reload.</summary>
    [Test]
    public static void ASingleShotStaysASingleShot()
    {
        Weapon weapon = m_Weapons.All.First(weapon => weapon.Id == "base:rifle_allround");
        (int shots, int reloads) = Fire(weapon, new MovementSettings { Reloading = ReloadRule.Never }, EffectValues.None with { SingleShot = true }, 20);
        Check.That(shots > 2 && reloads >= shots - 1, $"{shots} shots, {reloads} reloads");
    }

    [Test]
    public static void GrenadesStayLimited()
    {
        Weapon grenade = m_Weapons.All.First(weapon => weapon.Id == "base:grenade_frag");
        (int thrown, _) = Fire(grenade, new MovementSettings { Reloading = ReloadRule.Never, EndlessAmmo = true }, null, 20);
        Check.That(thrown == 1, $"{thrown}");
    }

    [Test]
    public static void PlayersLearnTheRules()
    {
        using var match = new TestMatch(TestMatch.Defaults with { EndlessAmmo = true, Reloading = (int)ReloadRule.Never });
        TestPlayer anna = match.Join("Anna");
        int before = anna.Client.State.Active.Magazine;
        anna.Buttons = InputButtons.Fire;
        match.Run(2);
        Check.That(anna.Client.Session.Movement is { EndlessAmmo: true, Reloading: ReloadRule.Never }, "the rules arrive");
        Check.That(anna.Predicted.Count > 0 && before > 0 && anna.Client.State.Active.Magazine == before, $"{anna.Client.State.Active.Magazine} of {before}");
    }

    private static (int Shots, int Reloads) Fire(Weapon weapon, MovementSettings rules, EffectValues? effects = null, double seconds = 400)
    {
        const int rate = 64;
        PlayerState state = new() { Modifiers = MovementModifiers.None, Effects = effects ?? EffectValues.None, OnGround = true };
        WeaponHandling.Clear(ref state, m_Weapons);
        byte number = (byte)m_Weapons.All.ToList().IndexOf(weapon);
        WeaponHandling.Give(ref state, m_Weapons, number);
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
