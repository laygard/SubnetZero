using System;
using System.IO;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Tests;

/// <summary>Damage depends on the distance: shotguns are deadly close by, rifles hardly care.</summary>
internal static class FalloffTests
{
    private static Weapon Of(string id) => TestMatch.BaseContent.Weapons.All.First(weapon => weapon.Id == $"base:{id}");

    [Test]
    public static void DamageFollowsTheCurve()
    {
        Weapon weapon = Of("shotgun_pump") with { DamageFalloff = [[5, 1], [15, 0.5f], [25, 0.1f]] };
        foreach ((float meters, float share) in new[] { (0f, 1f), (5, 1), (10, 0.75f), (15, 0.5f), (20, 0.3f), (25, 0.1f), (90, 0.1f) })
        {
            Check.Near(weapon.DamageShareAt(meters), share, 0.001f, $"{meters} m");
        }

        Check.Near((weapon with { DamageFalloff = null, DamageKeptPer25m = 0.5f }).DamageShareAt(50), 0.25f, 0.001f, "without a curve");
    }

    [Test]
    public static void BulletsLoseTheirForceOnTheWay()
    {
        GameMap map = GameMap.Parse("test", """{ "spawns": [{ "position": [0, 0, 0], "yaw": 0 }], "boxes": [{ "center": [0, -0.5, 0], "size": [200, 1, 200], "material": "a" }] }""");
        Weapon weapon = Of("shotgun_pump");
        float Hit(float meters) => HitTest.Trace(map, new Vector3(0, 1.2f, 0), -Vector3.UnitZ, weapon, [new PlayerPose(7, new Vector3(0, 0, -meters), false)]).Damage;
        Check.Near(Hit(3), weapon.Damage, 0.01f, "close");
        Check.That(Hit(14) < Hit(3) * 0.55f && Hit(22) < Hit(3) * 0.25f && Hit(22) > 0, $"farther away: {Hit(3)}, {Hit(14)}, {Hit(22)}");
    }

    [Test]
    public static void EveryClassHasItsDistance()
    {
        foreach (Weapon weapon in TestMatch.BaseContent.Weapons.All.Where(weapon => weapon.Id.StartsWith("base:", StringComparison.Ordinal)))
        {
            (float near, float middle, float far) = (weapon.DamageShareAt(4), weapon.DamageShareAt(15), weapon.DamageShareAt(50));
            bool right = weapon.Class switch
            {
                WeaponClass.Shotgun => near == 1 && middle < 0.5f && weapon.Damage * weapon.Pellets >= 140,
                WeaponClass.Pistol or WeaponClass.Smg => near == 1 && middle > 0.8f && far is > 0.3f and < 0.7f,
                WeaponClass.Rifle or WeaponClass.MachineGun => middle == 1 && far is > 0.8f and < 1,
                WeaponClass.Sniper => far == 1,
                _ => true,
            };
            Check.That(right, $"{weapon.Id}: {near}, {middle}, {far}");
        }
    }

    [Test]
    public static void BladesAreWorthTheWayToTheOpponent()
    {
        double Seconds(string id)
        {
            Weapon weapon = Of(id);
            int blows = (int)Math.Ceiling(100.0 / Protection.Absorb(weapon.Damage, HitZone.Chest, weapon.ArmorPenetration, 100, true).Damage);
            return (blows - 1) * 60 / weapon.FireRateRpm;
        }

        Check.That(Seconds("axe") == 0, "one blow of the axe is enough, even through a vest");
        foreach (string id in new[] { "knife", "machete", "crowbar" })
        {
            Check.That(Seconds(id) < 0.9, $"{id}: {Seconds(id)}");
            Check.That(Of(id).FireRateRpm > Of("axe").FireRateRpm, $"{id} is quicker than the axe");
        }
    }

    [Test]
    public static void WrongCurvesAreRefused()
    {
        foreach (string curve in new[] { "[]", "[[5]]", "[[5, 1], [5, 0.5]]", "[[5, 0.5], [9, 0.8]]", "[[5, 1], [9, 0]]", "[[-1, 1]]", "[[5, 1.5]]", "[null]" })
        {
            using var mods = new TestMods();
            mods.Add("one", ("weapons/a.json", $$"""{ "change": "base:shotgun_pump", "damageFalloff": {{curve}} }"""));
            bool refused = false;
            try
            {
                mods.Load("one");
            }
            catch (Exception exception) when (exception is ModException or InvalidDataException)
            {
                refused = true;
            }

            Check.That(refused, curve);
        }
    }

    [Test]
    public static void ModsWithTheSimpleValueStillWork()
    {
        using var mods = new TestMods();
        mods.Add("one", ("weapons/a.json", """{ "change": "base:shotgun_pump", "damageKeptPer25m": 0.9 }"""));
        Weapon changed = mods.Load("one").Weapons.All.First(weapon => weapon.Id == "base:shotgun_pump");
        Check.That(changed.DamageFalloff is null && changed.DamageKeptPer25m == 0.9f, "the curve is gone");
    }
}
