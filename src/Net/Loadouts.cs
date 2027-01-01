using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>What a loadout buys now, and what it leaves out with the key of the reason.</summary>
public sealed record LoadoutOrder(IReadOnlyList<string> Buy, IReadOnlyList<(string Id, string Reason)> Skipped);

/// <summary>
/// Lists of weapons and equipment that a player puts together once and then buys with one key.
/// One weapon for each hand slot, one protection and as many grenades as fit into the pockets, also several of a kind.
/// </summary>
public static class Loadouts
{
    public const int Count = 5;
    private const int GrenadeKinds = WeaponHandling.LastSlot - WeaponHandling.FirstGrenadeSlot + 1;

    /// <summary>Puts something in or takes it out. What needs the same place goes out for it. Of a grenade each click adds one, and after the last one that fits all of them go.</summary>
    public static void Toggle(List<string> loadout, string id, WeaponCatalog weapons, IReadOnlyList<ItemInfo> items)
    {
        Weapon? weapon = Find(weapons, id);
        int present = loadout.Count(other => other == id);
        if (present >= (weapon is { IsGrenade: true } ? weapon.Magazine : 1))
        {
            loadout.RemoveAll(other => other == id);
            return;
        }

        if (weapon is not null)
        {
            if (!weapon.IsGrenade)
            {
                loadout.RemoveAll(other => Find(weapons, other) is Weapon old && !old.IsGrenade && old.Slot == weapon.Slot);
            }
            else
            {
                List<string> grenades = [.. loadout.Where(other => Find(weapons, other)?.IsGrenade == true)];
                if (present == 0 && grenades.Distinct().Count() >= GrenadeKinds)
                {
                    loadout.RemoveAll(other => other == grenades[0]);
                }
                else if (grenades.Count >= GrenadeSet.MostBought)
                {
                    loadout.Remove(grenades.FirstOrDefault(other => other != id) ?? id);
                }
            }
        }
        else if (items.FirstOrDefault(item => item.Id == id) is ItemInfo { Armor: > 0 })
        {
            loadout.RemoveAll(other => items.Any(item => item.Id == other && item.Armor > 0));
        }

        loadout.Add(id);
    }

    /// <summary>The loadout as one side can buy it: weapons of the opponents give way to their counterparts.</summary>
    /// <param name="otherSide">Tells whether a weapon belongs to the opponents.</param>
    public static List<string> ForSide(IEnumerable<string> loadout, WeaponCatalog weapons, Func<Weapon, bool> otherSide)
    {
        // The second of a kind stays the second, so only what both sides share in the list falls together.
        List<string> all = [.. loadout];
        return all.Select((id, i) => (Id: Find(weapons, id) is { Counterpart: string counterpart } weapon && otherSide(weapon) ? counterpart : id, Turn: all.Take(i).Count(other => other == id)))
            .Distinct().Select(entry => entry.Id).ToList();
    }

    public static int PriceOf(IEnumerable<string> loadout, WeaponCatalog weapons, IReadOnlyList<ItemInfo> items) =>
        loadout.Sum(id => Find(weapons, id)?.Price ?? items.FirstOrDefault(item => item.Id == id)?.Price ?? 0);

    /// <summary>The main weapon comes first, then pistol, protection, grenades and the rest, as long as the money lasts.</summary>
    /// <param name="otherSide">Tells whether a weapon belongs to the opponents.</param>
    public static LoadoutOrder Order(
        IEnumerable<string> loadout, WeaponCatalog weapons, IReadOnlyList<ItemInfo> items, in PlayerState state, in OwnStatus own, IReadOnlyCollection<byte> banned, Func<Weapon, bool> otherSide)
    {
        var buy = new List<string>();
        var skipped = new List<(string, string)>();
        OwnStatus left = own;
        PlayerState carried = state;
        var seen = new Dictionary<string, int>();
        foreach (string id in loadout.OrderBy(id => RankOf(id, weapons, items)))
        {
            string? problem;
            int price;
            if (Find(weapons, id) is Weapon weapon)
            {
                int turn = seen[id] = seen.GetValueOrDefault(id) + 1;
                problem = weapon.Price <= 0 ? "shop.banned" : weapon.IsGrenade && turn <= CountOf(weapons.NumberOf(id), state) ? "shop.owned"
                    : ShopAdvice.Problem(weapon, weapons, carried, left, banned, otherSide(weapon));
                price = weapon.Price;
            }
            else if (items.FirstOrDefault(item => item.Id == id && item.MenuPosition > 0) is ItemInfo item)
            {
                problem = ShopAdvice.Problem(item, left);
                price = item.Price;
            }
            else
            {
                // From a mod that is not active here.
                continue;
            }

            if (problem is null)
            {
                buy.Add(id);
                left = left with { Money = left.Money - price };
                if (Find(weapons, id) is { IsGrenade: true })
                {
                    WeaponHandling.Give(ref carried, weapons, weapons.NumberOf(id));
                }
            }
            else if (problem != "shop.owned")
            {
                skipped.Add((id, problem));
            }
        }

        return new LoadoutOrder(buy, skipped);
    }

    private static int CountOf(byte number, in PlayerState state)
    {
        int count = 0;
        for (int slot = WeaponHandling.FirstGrenadeSlot; slot <= WeaponHandling.LastSlot; slot++)
        {
            count += state.SlotAt(slot).Weapon == number ? state.SlotAt(slot).Magazine : 0;
        }

        return count;
    }

    private static int RankOf(string id, WeaponCatalog weapons, IReadOnlyList<ItemInfo> items) =>
        Find(weapons, id) is Weapon weapon ? (weapon.IsGrenade ? 4 : weapon.Slot == 3 ? 5 : weapon.Slot)
        : items.Any(item => item.Id == id && item.Armor > 0) ? 3 : 6;

    private static Weapon? Find(WeaponCatalog weapons, string id) => weapons.All.FirstOrDefault(weapon => weapon.Id == id);
}
