using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>
/// Decides which figure everybody sees. Players only send their wish, so that the figures
/// always fit the sides of the match and give away nothing in modes with secret roles.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The team that attacks. Red, unless the script of the mode says something else.</summary>
    private int m_Attackers = 2;

    void IScriptWorld.SetAttackers(int team) => m_Attackers = team is 1 or 2 ? team : m_Attackers;

    /// <summary>Cheap enough for every tick. That way no change of team, side or wish can be forgotten.</summary>
    private void UpdateFigures()
    {
        foreach (Session session in m_Sessions.Values)
        {
            byte figure = FigureOf(session);
            if (session.Shown.Character != figure || session.Shown.Skins != session.Cosmetics.Skins)
            {
                session.Shown = session.Cosmetics with { Character = figure };
                SendToAll(new CosmeticsMessage(session.PlayerId, session.Shown));
            }
        }
    }

    private byte FigureOf(Session session)
    {
        IReadOnlyList<CharacterInfo> characters = Content.Characters;
        int Find(Func<CharacterInfo, bool> fits)
        {
            for (int i = 0; i < Math.Min(characters.Count, byte.MaxValue + 1); i++)
            {
                if (fits(characters[i]))
                {
                    return i;
                }
            }

            return -1;
        }

        int wish = session.Cosmetics.Character < characters.Count && !characters[session.Cosmetics.Character].Reserved ? session.Cosmetics.Character
            : Math.Max(0, Find(character => !character.Reserved));
        if (session.Figure is string own && Find(character => character.Id == own) is int given and >= 0)
        {
            return (byte)given;
        }

        if (m_Mode.Character is string everybody)
        {
            return (byte)Math.Max(0, Find(character => character.Id == everybody));
        }

        if (session.Team == 0 || characters.Count == 0)
        {
            return (byte)wish;
        }

        // Figures without a side fit both.
        string side = session.Team == m_Attackers ? CharacterInfo.Attackers : CharacterInfo.Defenders;
        int figure = characters[wish].Side is null || characters[wish].Side == side ? wish : Find(character => character.Side == side && !character.Reserved);
        return (byte)(figure >= 0 ? figure : wish);
    }
}
