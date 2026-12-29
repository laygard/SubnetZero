using System;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <summary>The shield of a player as everybody sees it.</summary>
/// <param name="Weapon">Its number in the list of weapons.</param>
/// <param name="Raised">0 to 1, while it is in the hands.</param>
/// <param name="Damage">0 for a new one to 3 for one that is about to break.</param>
public readonly record struct CarriedShield(byte Weapon, float Raised, byte Damage)
{
    public const int WorstDamage = 3;
    private const int Steps = 63;

    internal byte Packed => (byte)((Math.Clamp((int)MathF.Round(Raised * Steps), 0, Steps) << 2) | (Damage & 3));

    internal static CarriedShield Unpack(byte weapon, byte packed) => new(weapon, (packed >> 2) / (float)Steps, (byte)(packed & 3));

    /// <summary>Null if the player has none.</summary>
    public static CarriedShield? Of(in PlayerState state, WeaponCatalog weapons)
    {
        if (state.Primary.IsEmpty || weapons[state.Primary.Weapon].Shield is not ShieldInfo shield)
        {
            return null;
        }

        float lost = 1 - (state.Primary.Reserve / (float)shield.Health);
        return new CarriedShield(state.Primary.Weapon, state.ActiveSlot == 1 ? state.AimShare : 0, (byte)Math.Clamp((int)MathF.Ceiling(lost * WorstDamage), 0, WorstDamage));
    }

    /// <summary>The same place the server calculates with.</summary>
    /// <param name="inHands">Number of the weapon in the hands.</param>
    public ShieldCover CoverOf(WeaponCatalog weapons, byte inHands, bool crouching) =>
        Weapon < weapons.All.Count && weapons[Weapon].Shield is ShieldInfo shield ? Trim(shield, shield.Cover(inHands == Weapon, Raised, crouching)) : default;

    private static ShieldCover Trim(ShieldInfo shield, ShieldCover cover) => cover.OnBack && !shield.CoversBack ? default : cover;
}
