using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <param name="Address">Where the player comes from, empty for bots.</param>
/// <param name="Playing">False while the player is still loading.</param>
public sealed record ConnectedPlayer(RosterEntry Entry, string Address, bool Playing);

/// <summary>What the person who runs the server can do. Only from the thread of the server, others use <see cref="ServerHost.Ask"/>.</summary>
public sealed partial class GameServer
{
    /// <summary>The text belongs to the base game, so all players see it in their own language.</summary>
    private const string SayPrefix = "server.say|";

    /// <summary>Limit for one line of <see cref="Say"/>, so that it fits into a message together with its key.</summary>
    public const int MaxSayLength = 80;

    public string MapId => m_Map.Id;

    public IReadOnlyList<ConnectedPlayer> ListPlayers() => GetRoster()
        .Zip(m_Sessions.Values, (entry, session) => new ConnectedPlayer(entry, session.IsBot ? "" : session.EndPoint.Address.ToString(), session.Ready)).ToList();

    /// <summary>Removes a player at once. Bots stay, they follow the settings.</summary>
    public bool Kick(ushort playerId)
    {
        if (m_Sessions.Values.FirstOrDefault(session => session.PlayerId == playerId && !session.IsBot) is not Session session)
        {
            return false;
        }

        Kick((ModApi.IScriptPlayer)session);
        RemoveKicked();
        return true;
    }

    /// <summary>Puts somebody into a team, whatever he has chosen himself. Counts until the match ends.</summary>
    public bool MoveToTeam(ushort playerId, byte team)
    {
        if (!m_Mode.HasTeams || team is not (1 or 2) || m_Sessions.Values.FirstOrDefault(session => session.PlayerId == playerId) is not Session session || session.Team == team)
        {
            return false;
        }

        session.Team = team;
        session.MovedByHost = true;
        m_RosterChanged = true;
        if (((ModApi.IScriptPlayer)session).Alive)
        {
            // Not in the middle of the new enemies.
            session.Relocate();
        }

        return true;
    }

    /// <summary>A line for all players.</summary>
    public void Say(string text)
    {
        // "|" separates the values of a text.
        string line = TextRules.Clean(text.Replace('|', '/'), MaxSayLength);
        while (Encoding.UTF8.GetByteCount(SayPrefix + line) > byte.MaxValue)
        {
            line = TextRules.Clean(line, line.Length - 1);
        }

        SendToAll(new ChatMessage(SayPrefix + line));
    }

    /// <summary>Ends the running match and begins a new one on this map, or on the next one of the rotation.</summary>
    /// <returns>False if the map does not exist.</returns>
    public bool StartMap(string? id = null)
    {
        if (id is not null && !SetNextMap(id))
        {
            return false;
        }

        if (m_Started)
        {
            Restart();
        }
        else
        {
            // Everybody is still loading, the match begins on the new map by itself.
            ChooseNextMap();
        }

        return true;
    }
}
