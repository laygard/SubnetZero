using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

public static class LoadoutTests
{
    private static readonly ModContent m_Content = TestMatch.BaseContent;

    [Test]
    public static void EveryPlaceHoldsOneWeaponOrProtection()
    {
        List<string> loadout = [];
        foreach (string id in new[] { "base:rifle_heavy", "base:pistol_revolver", "base:vest", "base:grenade_frag", "base:rifle_allround", "base:vest_helmet", "base:grenade_smoke" })
        {
            Loadouts.Toggle(loadout, id, m_Content.Weapons, m_Content.Items);
        }

        Check.That(!loadout.Contains("base:rifle_heavy") && loadout.Contains("base:rifle_allround"), "the second rifle takes the place of the first one");
        Check.That(!loadout.Contains("base:vest") && loadout.Contains("base:vest_helmet"), "one protection");
        Check.That(loadout.Count == 5, string.Join(", ", loadout));
        Loadouts.Toggle(loadout, "base:grenade_frag", m_Content.Weapons, m_Content.Items);
        Check.That(loadout.Count == 4 && !loadout.Contains("base:grenade_frag"), "the second click takes it out again");
        foreach (Weapon grenade in m_Content.Weapons.All.Where(weapon => weapon.IsGrenade))
        {
            if (!loadout.Contains(grenade.Id))
            {
                Loadouts.Toggle(loadout, grenade.Id, m_Content.Weapons, m_Content.Items);
            }
        }

        int kinds = loadout.Count(id => m_Content.Weapons.All.Any(weapon => weapon.Id == id && weapon.IsGrenade));
        Check.That(kinds == WeaponHandling.LastSlot - WeaponHandling.FirstGrenadeSlot + 1, $"{kinds} kinds of grenades fit into the pockets");
    }

    [Test]
    public static void MoneyGoesToTheMostImportantThingsFirst()
    {
        string[] loadout = ["base:grenade_frag", "base:vest_helmet", "base:rifle_heavy", "unknown:thing"];
        int rifle = m_Content.Weapons.All.First(weapon => weapon.Id == "base:rifle_heavy").Price;
        LoadoutOrder all = Order(loadout, 16000);
        Check.That(all.Buy.SequenceEqual(["base:rifle_heavy", "base:vest_helmet", "base:grenade_frag"]) && all.Skipped.Count == 0, string.Join(", ", all.Buy));
        LoadoutOrder part = Order(loadout, rifle + 400);
        Check.That(part.Buy[0] == "base:rifle_heavy" && part.Skipped.Contains(("base:vest_helmet", "shop.no_money")), string.Join(", ", part.Buy));
        LoadoutOrder other = Order(loadout, 16000, weapon => weapon.Slot == 1);
        Check.That(other.Skipped.Single() == ("base:rifle_heavy", "shop.other_side") && other.Buy.Count == 2, "what belongs to the other side is left out");
    }

    [Test]
    public static void EachSideGetsItsOwnWeaponsFromALoadout()
    {
        WeaponCatalog weapons = m_Content.Weapons;
        string[] loadout = ["base:rifle_allround", "base:pistol_revolver", "base:vest", "base:grenade_fire", "base:grenade_molotov"];
        List<string> attackers = Loadouts.ForSide(loadout, weapons, weapon => weapon.Side == "defenders");
        List<string> defenders = Loadouts.ForSide(loadout, weapons, weapon => weapon.Side == "attackers");
        Check.That(attackers.SequenceEqual(["base:rifle_heavy", "base:pistol_revolver", "base:vest", "base:grenade_molotov"]), string.Join(", ", attackers));
        Check.That(defenders.SequenceEqual(["base:rifle_allround", "base:pistol_revolver", "base:vest", "base:grenade_fire"]), string.Join(", ", defenders));
        Check.That(Loadouts.PriceOf(attackers, weapons, m_Content.Items) != Loadouts.PriceOf(loadout, weapons, m_Content.Items), "the price is that of the own weapons");
        Check.That(Loadouts.ForSide(loadout, weapons, _ => false).SequenceEqual(loadout), "nothing changes without sides");
        string[] alone = weapons.All.Where(weapon => weapon.Side is not null && weapon.Counterpart is null).Select(weapon => weapon.Id).ToArray();
        Check.That(alone.Length == 0, "without counterpart: " + string.Join(", ", alone));
    }

    private static LoadoutOrder Order(string[] loadout, int money, Func<Weapon, bool>? otherSide = null)
    {
        PlayerState state = default;
        WeaponHandling.Clear(ref state, m_Content.Weapons);
        return Loadouts.Order(loadout, m_Content.Weapons, m_Content.Items, state, new OwnStatus(100, 0, false, money, true), [], otherSide ?? (_ => false));
    }

    [Test]
    public static void TheHostCanMovePlayersBetweenTeams()
    {
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = "base:team_deathmatch" });
        TestPlayer first = match.Join("A");
        TestPlayer second = match.Join("B");
        match.Run(0.5);
        byte wanted = (byte)(3 - first.Client.Team);
        first.Client.WantedTeam = first.Client.Team;
        Check.That(match.Server.MoveToTeam(first.Client.Session.PlayerId, wanted), "moved");
        Check.That(!match.Server.MoveToTeam(first.Client.Session.PlayerId, wanted), "is there already");
        Check.That(!match.Server.MoveToTeam(first.Client.Session.PlayerId, 3), "no such team");
        match.Run(0.5);
        Check.That(first.Client.Team == wanted && second.Client.Team == wanted, $"both in one team: {first.Client.Team} {second.Client.Team}");
    }
}
