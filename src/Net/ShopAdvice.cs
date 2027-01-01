using System.Collections.Generic;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>
/// Tells the player before the click why something cannot be bought, with the same texts the server would answer.
/// Only for the display: the server decides and may know more, for example when a script changes a price.
/// </summary>
public static class ShopAdvice
{
    /// <summary>Key of the reason, or null if nothing speaks against it.</summary>
    /// <param name="otherSide">The weapon belongs to the opponents.</param>
    public static string? Problem(Weapon weapon, WeaponCatalog weapons, in PlayerState state, in OwnStatus own, IReadOnlyCollection<byte> banned, bool otherSide = false)
    {
        byte number = weapons.NumberOf(weapon.Id);
        return Contains(banned, number) ? "shop.banned"
            : otherSide ? "shop.other_side"
            : !own.ShopOpen ? "shop.closed"
            : Has(weapon, number, state) ? "shop.owned"
            : own.Money < weapon.Price ? "shop.no_money"
            : weapon.IsGrenade && !HasRoom(number, state) ? "shop.full" : null;
    }

    public static string? Problem(ItemInfo item, in OwnStatus own) =>
        !own.ShopOpen ? "shop.closed"
        : item.Armor > 0 && own.Armor >= item.Armor && (own.Helmet || !item.Helmet) ? "shop.owned"
        : own.Money < item.Price ? "shop.no_money" : null;

    private static bool Contains(IReadOnlyCollection<byte> banned, byte number)
    {
        foreach (byte entry in banned)
        {
            if (entry == number)
            {
                return true;
            }
        }

        return false;
    }

    private static bool Has(Weapon weapon, byte number, in PlayerState state)
    {
        for (int slot = 1; slot <= WeaponHandling.LastSlot; slot++)
        {
            WeaponSlot content = state.SlotAt(slot);
            if (content.Weapon == number && ((!weapon.IsGrenade && !weapon.IsThrown) || content.Magazine >= weapon.Magazine))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasRoom(byte number, in PlayerState state)
    {
        if (GrenadeSet.Carried(state) >= GrenadeSet.MostBought)
        {
            return false;
        }

        for (int slot = WeaponHandling.FirstGrenadeSlot; slot <= WeaponHandling.LastSlot; slot++)
        {
            WeaponSlot content = state.SlotAt(slot);
            if (content.IsEmpty || content.Weapon == number)
            {
                return true;
            }
        }

        return false;
    }
}
