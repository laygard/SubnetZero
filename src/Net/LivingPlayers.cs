using System.Collections.Generic;
using System.Linq;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <param name="Alive">Living players: blue or, without teams, everybody first, then red.</param>
/// <param name="Total">All players, in the same order.</param>
public readonly record struct LivingPlayers((int First, int Second) Alive, (int First, int Second) Total)
{
    /// <summary>
    /// Null where the numbers say nothing or too much: with a quick return everybody is alive most of the time,
    /// and with secret roles the number alone would tell that somebody was killed.
    /// </summary>
    public static LivingPlayers? Count(GameModeInfo mode, IReadOnlyList<RosterEntry> roster, IEnumerable<PlayerSnapshot> others, ushort self, bool selfAlive)
    {
        if (mode.Respawn || mode.Secret)
        {
            return null;
        }

        HashSet<ushort> alive = others.Where(player => player.Alive).Select(player => player.PlayerId).ToHashSet();
        if (selfAlive)
        {
            alive.Add(self);
        }

        List<RosterEntry> second = roster.Where(entry => mode.HasTeams && entry.Team == 2).ToList();
        List<RosterEntry> first = roster.Except(second).ToList();
        return new LivingPlayers(
            (first.Count(entry => alive.Contains(entry.PlayerId)), second.Count(entry => alive.Contains(entry.PlayerId))),
            (first.Count, second.Count));
    }
}
