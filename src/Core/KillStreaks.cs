using System;
using System.Collections.Generic;

namespace SubnetZero.Core;

/// <summary>What is called out for kills in a row. First those within a few seconds, then those within one life.</summary>
public enum StreakCall
{
    DoubleKill,
    MultiKill,
    UltraKill,
    MonsterKill,
    KillingSpree,
    Rampage,
    Dominating,
    Unstoppable,
    Godlike,
}

/// <summary>Counts the kills of one player: how many follow each other quickly, and how many there are without an own death.</summary>
public sealed class KillStreaks
{
    /// <summary>Every kill gives this much time for the next one.</summary>
    public const double ChainSeconds = 4;

    /// <summary>So many kills without an own death are one step.</summary>
    public const int KillsPerStep = 5;

    private double m_Last = double.NegativeInfinity;
    private int m_Chain;
    private int m_Life;

    public static bool IsChain(StreakCall call) => call <= StreakCall.MonsterKill;

    /// <param name="now">In seconds, from any beginning.</param>
    /// <param name="alive">A grenade can still kill somebody after the own death. That does not begin the next life.</param>
    /// <returns>What has been reached with this kill: nothing, one or both.</returns>
    public IReadOnlyList<StreakCall> Kill(double now, bool alive)
    {
        m_Chain = now - m_Last <= ChainSeconds ? m_Chain + 1 : 1;
        m_Last = now;
        var calls = new List<StreakCall>(2);
        if (m_Chain >= 2)
        {
            calls.Add((StreakCall)Math.Min((int)StreakCall.DoubleKill + m_Chain - 2, (int)StreakCall.MonsterKill));
        }

        if (alive && ++m_Life % KillsPerStep == 0)
        {
            calls.Add((StreakCall)Math.Min((int)StreakCall.KillingSpree + (m_Life / KillsPerStep) - 1, (int)StreakCall.Godlike));
        }

        return calls;
    }

    public void Die() => m_Life = 0;

    /// <summary>A new match.</summary>
    public void Reset() => (m_Last, m_Chain, m_Life) = (double.NegativeInfinity, 0, 0);
}
