using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <summary>Keeps both teams about equally large: bots change first, players only when it cannot be helped and never in the middle of a life.</summary>
public sealed partial class GameServer
{
    /// <summary>With one more, both teams are as equal as an odd number allows.</summary>
    private const int UnevenBy = 2;

    /// <summary>So long bots have time to fill the gap, and whoever has lost the connection to come back.</summary>
    private const double BalanceAfterSeconds = 3;

    /// <summary>First only the last one who came has to change. If that one just does not die, it is anybody's turn after this time.</summary>
    private const double BalanceAnybodyAfterSeconds = 20;

    private const float MovedBannerSeconds = 5;
    private const string MovedText = "team.moved";

    private readonly List<Session> m_Moved = [];

    /// <summary>Since when the teams are uneven, 0 if they are not.</summary>
    private uint m_UnevenTick;

    private int TeamSize(byte team) => m_Sessions.Values.Count(session => session.Team == team);

    /// <summary>For somebody new. Where the script decides about the teams it does so later.</summary>
    private byte TeamForNewcomer() => !m_Mode.HasTeams ? (byte)0 : m_Mode.TeamChoice ? SmallerTeam() : (byte)1;

    private byte SmallerTeam() => TeamSize(1) <= TeamSize(2) ? (byte)1 : (byte)2;

    /// <summary>The team that has to give somebody away, or 0.</summary>
    private byte CrowdedTeam()
    {
        int difference = m_Mode.ChoosesTeams && Settings.BalanceTeams ? TeamSize(1) - TeamSize(2) : 0;
        return difference >= UnevenBy ? (byte)1 : difference <= -UnevenBy ? (byte)2 : (byte)0;
    }

    /// <summary>Whoever the host has put into a team stays there.</summary>
    private IEnumerable<Session> MovableIn(byte team) => m_Sessions.Values.Where(session => session.Team == team && session.Ready && !session.MovedByHost);

    /// <summary>Wishes only count if they do not make the teams more uneven. Without the rule everybody is free.</summary>
    private bool MayChangeTo(byte team, Session session) =>
        team is 1 or 2 && team != session.Team && (!Settings.BalanceTeams || TeamSize(team) < TeamSize(session.Team));

    /// <summary>Before the first life, so nobody has to die for it. 0 leaves the choice to the server.</summary>
    private void ChooseFirstTeam(Session session, byte team)
    {
        if (m_Mode.ChoosesTeams && team != session.Team && FirstTeam.IsOpen(GetRoster(), session.PlayerId, team, Settings.BalanceTeams))
        {
            ChangeTeam(session, team);
        }
    }

    private void ChangeTeam(Session session, byte team)
    {
        session.Team = team;
        m_RosterChanged = true;
        if (session.Ready)
        {
            // Before the next start, because modes have other places for the other team.
            m_Scripts.Raise("TeamChanged", ("player", session));
        }
    }

    private void WatchTeams() => m_UnevenTick = CrowdedTeam() == 0 ? 0 : m_UnevenTick == 0 ? Tick : m_UnevenTick;

    /// <summary>In modes with a quick restart: right before somebody begins a new life.</summary>
    private void BalanceBeforeLife(Session session)
    {
        byte crowded = CrowdedTeam();
        if (crowded == 0 || session.Team != crowded || session.MovedByHost)
        {
            return;
        }

        if (!session.IsBot)
        {
            double uneven = m_UnevenTick == 0 ? 0 : (Tick - m_UnevenTick) * (double)m_TickSeconds;
            List<Session> movable = MovableIn(crowded).ToList();
            if (uneven < BalanceAfterSeconds || movable.Any(other => other.IsBot)
                || (uneven < BalanceAnybodyAfterSeconds && movable.MaxBy(other => other.Joined) != session))
            {
                return;
            }
        }

        MoveForBalance(session);
    }

    /// <summary>Between two rounds or matches nobody is in the middle of anything, so everything is put right at once.</summary>
    private void BalanceBetweenRounds()
    {
        while (CrowdedTeam() is byte crowded and not 0
            && MovableIn(crowded).OrderByDescending(session => session.IsBot).ThenBy(session => session.IsBot && session.Alive).ThenByDescending(session => session.Joined).FirstOrDefault() is Session session)
        {
            MoveForBalance(session);
        }
    }

    private void MoveForBalance(Session session)
    {
        ChangeTeam(session, (byte)(3 - session.Team));
        if (!session.IsBot)
        {
            m_Moved.Add(session);
        }
    }

    /// <summary>After the scripts, so that the banner of a new round does not hide it.</summary>
    private void TellMoved()
    {
        foreach (Session session in m_Moved)
        {
            string text = $"{MovedText}|{(session.Team == 1 ? "team.blue" : "team.red")}";
            SendTo(session, new BannerMessage(text, MovedBannerSeconds));
            // Can still be read when the banner is gone.
            SendTo(session, new ChatMessage(text));
        }

        m_Moved.Clear();
    }
}
