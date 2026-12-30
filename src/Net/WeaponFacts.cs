using System;
using System.Collections.Generic;
using System.Globalization;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <param name="Key">Text key of the name.</param>
/// <param name="Share">0 to 1, compared with the best weapons.</param>
public readonly record struct WeaponFact(string Key, float Share, string Value);

/// <summary>The values of a weapon as bars that can be compared at a glance.</summary>
public static class WeaponFacts
{
    // What fills a bar completely. A few extreme weapons go beyond it.
    private const float BestDamage = 120;
    private const float BestRate = 1000;
    private const float WorstSpread = 5;
    private const float BestMagazine = 100;
    private const float BestRadius = 10;
    private const float BestSeconds = 20;
    private const float MeleeReach = 2.5f;

    /// <summary>The share of the damage that is left here says how well a weapon works from far away.</summary>
    private const float FarMeters = 50;

    /// <summary>The same for weapons that do not reach that far, for example shotguns.</summary>
    private const float MiddleMeters = 15;

    /// <param name="blast">Factor for the radius of explosions in this match.</param>
    public static IReadOnlyList<WeaponFact> Of(Weapon weapon, float blast = 1)
    {
        var facts = new List<WeaponFact>();
        if (weapon.Grenade is GrenadeInfo grenade)
        {
            if (weapon.Damage > 0)
            {
                facts.Add(Fact("facts.damage", weapon.Damage / BestDamage, Number(weapon.Damage)));
            }

            float radius = grenade.Radius * (grenade.Effect == GrenadeEffect.Explosion ? blast : 1);
            facts.Add(Fact("facts.radius", radius / BestRadius, $"{Number(radius)} m"));
            if (grenade.DurationSeconds > 0)
            {
                facts.Add(Fact("facts.duration", grenade.DurationSeconds / BestSeconds, $"{Number(grenade.DurationSeconds)} s"));
            }

            return facts;
        }

        facts.Add(Fact("facts.damage", weapon.Damage * weapon.Pellets / BestDamage, weapon.Pellets > 1 ? $"{weapon.Pellets} x {weapon.Damage}" : Number(weapon.Damage)));
        // A burst counts with all its shots.
        float rate = weapon.Burst > 1 ? 60 * weapon.Burst / ((60 / weapon.FireRateRpm) + ((weapon.Burst - 1) * 60 / weapon.BurstRpm)) : weapon.FireRateRpm;
        facts.Add(Fact("facts.rate", rate / BestRate, $"{Math.Round(rate / 10) * 10:0}"));
        if (weapon.Class == WeaponClass.Melee)
        {
            facts.Add(Fact("facts.range", weapon.Range / MeleeReach, $"{Number(weapon.Range)} m"));
        }
        else
        {
            float spread = weapon.HasZoom ? Math.Min(weapon.ZoomSpread, weapon.SpreadStanding) : weapon.SpreadStanding;
            float accuracy = 1 - MathF.Sqrt(Math.Clamp(spread / WorstSpread, 0, 1));
            facts.Add(Fact("facts.accuracy", accuracy, $"{MathF.Round(accuracy * 100)} %"));
            float kept = weapon.DamageShareAt(FarMeters), middle = weapon.DamageShareAt(MiddleMeters);
            facts.Add(weapon.Range < FarMeters && weapon.DamageFalloff is not null ? Fact("facts.middle", middle, $"{MathF.Round(middle * 100)} %")
                : weapon.Range < FarMeters ? Fact("facts.range", weapon.Range / FarMeters * weapon.DamageKeptPer25m, $"{Number(weapon.Range)} m")
                : Fact("facts.far", kept, $"{MathF.Round(kept * 100)} %"));
        }

        facts.Add(Fact("facts.armor", weapon.ArmorPenetration, $"{MathF.Round(weapon.ArmorPenetration * 100)} %"));
        if (weapon.Magazine > 0)
        {
            facts.Add(Fact("facts.magazine", weapon.Magazine / BestMagazine, $"{weapon.Magazine} / {weapon.Reserve}"));
        }

        return facts;
    }

    private static WeaponFact Fact(string key, float share, string value) => new(key, Math.Clamp(share, 0, 1), value);

    private static string Number(float value) => value.ToString("0.#", CultureInfo.InvariantCulture);
}
