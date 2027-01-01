using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <summary>Which grenades a life begins with where weapons are chosen freely. Server and menu use the same rule, so the menu never promises too much.</summary>
public static class GrenadeSet
{
    /// <summary>More do not fit into the rule of the host.</summary>
    public const int Most = 8;

    /// <summary>So many can be carried out of a shop, no matter of which kinds.</summary>
    public const int MostBought = 5;

    private const int Kinds = WeaponHandling.LastSlot - WeaponHandling.FirstGrenadeSlot + 1;

    /// <summary>
    /// The wishes as far as they fit, then one of each kind in the order of the menu, then more of the same.
    /// So everybody has the full number, also without ever having chosen anything.
    /// </summary>
    /// <param name="wishes">Numbers of weapons, the most important first. The same one several times asks for several.</param>
    /// <returns>In the order of the menu, so that the pockets always look the same.</returns>
    public static IReadOnlyList<byte> Choose(IEnumerable<byte> wishes, int count, WeaponCatalog weapons, IReadOnlyCollection<byte> banned)
    {
        List<byte> all = [.. weapons.All.Where(weapon => weapon.IsGrenade && !weapon.Party).OrderBy(weapon => weapon.MenuPosition).Select(weapon => weapons.NumberOf(weapon.Id))];
        var chosen = new List<byte>();
        int most = all.Count == 0 ? 0 : all.Max(number => weapons[number].Magazine);
        // Without a wish behind it, a kind only comes up to the number of its round, so nobody gets two of one and none of another.
        IEnumerable<(byte Number, int Limit)> rest = Enumerable.Range(1, most).SelectMany(round => all.Select(number => (number, round)));
        foreach ((byte number, int limit) in wishes.Select(number => (number, int.MaxValue)).Concat(rest))
        {
            if (chosen.Count >= count)
            {
                break;
            }

            // A wish can come from anywhere, so it is checked like everything else a client sends.
            bool possible = number < weapons.All.Count && weapons[number].IsGrenade && !banned.Contains(number);
            if (possible && chosen.Count(other => other == number) < Math.Min(limit, weapons[number].Magazine) && (chosen.Contains(number) || chosen.Distinct().Count() < Kinds))
            {
                chosen.Add(number);
            }
        }

        return [.. chosen.OrderBy(number => weapons[number].MenuPosition).ThenBy(number => number)];
    }

    public static int Carried(in PlayerState state)
    {
        int count = 0;
        for (int slot = WeaponHandling.FirstGrenadeSlot; slot <= WeaponHandling.LastSlot; slot++)
        {
            WeaponSlot content = state.SlotAt(slot);
            count += content.IsEmpty ? 0 : content.Magazine;
        }

        return count;
    }

    /// <summary>One more of a kind. The newest wish comes first, so the oldest one falls out as soon as the pockets are full.</summary>
    public static void Wish(List<string> wishes, string id, int most)
    {
        wishes.Insert(0, id);
        for (int last = wishes.FindLastIndex(other => other == id); wishes.Count(other => other == id) > most; last = wishes.FindLastIndex(other => other == id))
        {
            wishes.RemoveAt(last);
        }

        if (wishes.Count > Most)
        {
            wishes.RemoveRange(Most, wishes.Count - Most);
        }
    }
}
