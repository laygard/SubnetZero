using System.Collections.Generic;
using System.Linq;

namespace SubnetZero.Net;

/// <summary>Which team somebody who joins may choose. The server decides, the client shows the same in advance.</summary>
public static class FirstTeam
{
    /// <summary>
    /// With the rule for equal teams the larger one is closed, unless a bot plays there: it changes to the other side with its next life.
    /// </summary>
    /// <param name="player">Whoever chooses. The server has already put them somewhere, so they do not count.</param>
    public static bool IsOpen(IEnumerable<RosterEntry> roster, ushort player, byte team, bool balanced)
    {
        if (team is not (1 or 2))
        {
            return false;
        }

        List<RosterEntry> others = [.. roster.Where(entry => entry.PlayerId != player)];
        return !balanced || others.Any(entry => entry.Team == team && entry.IsBot) || others.Count(entry => entry.Team == team) <= others.Count(entry => entry.Team == 3 - team);
    }
}
