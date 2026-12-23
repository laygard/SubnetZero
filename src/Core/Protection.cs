using System;

namespace SubnetZero.Core;

/// <summary>Armor and helmet. They only help where they are worn and wear out.</summary>
public static class Protection
{
    public const int FullArmor = 100;

    /// <summary>Returns the damage that reaches the player and how much armor is lost.</summary>
    public static (int Damage, int ArmorLoss) Absorb(int damage, HitZone zone, float penetration, int armor, bool helmet)
    {
        bool covered = armor > 0 && zone switch
        {
            HitZone.Head => helmet,
            HitZone.Legs => false,
            _ => true,
        };
        if (!covered)
        {
            return (damage, 0);
        }

        float passed = damage * penetration;
        float loss = (damage - passed) / 2;
        if (loss > armor)
        {
            // Worn out in the middle of the hit: the rest is not stopped any more.
            passed = damage - (armor * 2);
            loss = armor;
        }

        return (Math.Max(1, (int)MathF.Round(passed)), (int)MathF.Ceiling(loss));
    }
}
