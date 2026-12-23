using System.Collections.Generic;
using System.Linq;

namespace SubnetZero.Net;

/// <summary>Who may be watched after the own death. All sit in the same room, so the dead must not learn what the living could use.</summary>
public static class SpectatorRules
{
    /// <summary>Own team first. Nobody watches the opponents while friends are still alive.</summary>
    /// <param name="team">0 if there are no teams.</param>
    public static IReadOnlyList<PlayerSnapshot> Choices(IEnumerable<PlayerSnapshot> players, byte team)
    {
        List<PlayerSnapshot> alive = players.Where(player => player.Alive).OrderBy(player => player.PlayerId).ToList();
        List<PlayerSnapshot> friends = alive.Where(player => team != 0 && player.Team == team).ToList();
        return friends.Count > 0 ? friends : alive;
    }

    /// <summary>
    /// Flying around freely shows more than following somebody. In modes with rounds it is only possible when the own team
    /// has nobody left who could be told about it, and never where the roles are secret.
    /// </summary>
    public static bool MayFly(IEnumerable<PlayerSnapshot> players, byte team, bool respawn, bool secret) =>
        respawn || (!secret && team != 0 && !players.Any(player => player.Alive && player.Team == team));

    /// <summary>The next or previous one of the list. Stays with the same person when others join or die.</summary>
    /// <param name="current">0 if nobody is watched yet.</param>
    public static ushort Step(IReadOnlyList<PlayerSnapshot> choices, ushort current, int step)
    {
        if (choices.Count == 0)
        {
            return 0;
        }

        int index = choices.ToList().FindIndex(player => player.PlayerId == current);
        if (index >= 0)
        {
            return choices[(((index + step) % choices.Count) + choices.Count) % choices.Count].PlayerId;
        }

        // The one who was watched is gone: go on with whoever comes next.
        return choices.Where(player => player.PlayerId > current).Concat(choices).First().PlayerId;
    }
}
