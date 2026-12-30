using System.Linq;
using SubnetZero.Core;

namespace SubnetZero.Tests;

/// <summary>What comes out of the barrels.</summary>
internal static class FireTests
{
    private static readonly WeaponCatalog m_Weapons = TestMatch.BaseContent.Weapons;

    [Test]
    public static void SilencersHideFlameAndSparks()
    {
        Weapon[] silenced = [.. m_Weapons.All.Where(weapon => weapon.Look == ShotLook.Hidden && weapon.Projectile is null && weapon.FlashSize > 0)];
        Check.That(silenced.Length >= 3, "no silenced weapons");
        foreach (Weapon weapon in silenced)
        {
            MuzzleLook look = MuzzleLook.Of(weapon);
            Check.That(look is { Tongue: 0, Jets: 0, Sparks: 0 } && weapon.FlashSize * look.Ball < 0.3f, $"{weapon.Id} can be seen");
        }
    }

    [Test]
    public static void EveryKindOfFirearmBurnsInItsOwnWay()
    {
        Weapon[] loud = [.. m_Weapons.All.Where(weapon => weapon.Look == ShotLook.Bullet && weapon.FlashSize > 0)];
        WeaponClass[] kinds = [.. loud.Select(weapon => weapon.Class).Distinct()];
        Check.That(kinds.Length >= 6 && loud.Select(MuzzleLook.Of).Distinct().Count() == kinds.Length, "kinds look alike");
        foreach (Weapon weapon in loud)
        {
            MuzzleLook look = MuzzleLook.Of(weapon);
            // The ball, the flame and all jets have to fit into what MuzzleFlash draws at once.
            Check.That(look is { Ball: > 0, Tongue: > 0, Jets: <= 4, Sparks: <= 9 }, $"{weapon.Id} has no flame");
        }
    }
}
