using System;
using System.Runtime.CompilerServices;

namespace SubnetZero.Core;

/// <summary>What a power-up does to a player for a while. The first four help, the others are curses.</summary>
public enum Effect : byte
{
    /// <summary>More health than usual. What is left of it disappears at the end.</summary>
    Overheal,

    /// <summary>Additional armor that disappears at the end.</summary>
    Armor,
    Haste,
    Strength,

    /// <summary>Every magazine holds a single round.</summary>
    OneShot,

    /// <summary>Shots go anywhere.</summary>
    Wild,

    /// <summary>The keys for walking work the wrong way round.</summary>
    Inverted,
}

/// <summary>Ticks that are left of each <see cref="Effect"/>. Part of the state of a player, so server and client count and calculate the same.</summary>
[InlineArray(Count)]
public struct EffectTimers
{
    public const int Count = 7;

    public const float HasteFactor = 1.35f;
    public const float StrengthFactor = 1.5f;
    public const float WildDegrees = 7;

    /// <summary>Health and armor that somebody gets for a while.</summary>
    public const int ExtraPoints = 50;

    private ushort m_First;

    public readonly bool Has(Effect effect) => this[(int)effect] > 0;

    public static bool IsCurse(Effect effect) => effect >= Effect.OneShot;

    /// <summary>One tick less for all of them.</summary>
    public void Step()
    {
        for (int i = 0; i < Count; i++)
        {
            this[i] -= (ushort)(this[i] > 0 ? 1 : 0);
        }
    }

    /// <summary>Name in scripts, such as "one_shot".</summary>
    public static string NameOf(Effect effect) => effect == Effect.OneShot ? "one_shot" : effect.ToString().ToLowerInvariant();

    public static Effect? Find(string name)
    {
        foreach (Effect effect in Enum.GetValues<Effect>())
        {
            if (NameOf(effect) == name)
            {
                return effect;
            }
        }

        return null;
    }
}
