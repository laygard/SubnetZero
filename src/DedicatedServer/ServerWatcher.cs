using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SubnetZero.Net;

namespace SubnetZero.DedicatedServer;

/// <summary>Looks once a second what is going on and writes changes to the log.</summary>
internal sealed class ServerWatcher(ServerHost host, ServerLog log)
{
    private const double WarningPauseSeconds = 60;
    private const int SlowLooks = 3;

    private IReadOnlyList<ConnectedPlayer> m_Players = [];
    private string m_Map = "";
    private long m_LateTicks;
    private int m_SlowInARow;
    private long m_LastWarning;

    public void Look()
    {
        (IReadOnlyList<ConnectedPlayer> players, string map) = host.Ask(server => (server.ListPlayers(), server.MapId));
        players = players.Where(player => !player.Entry.IsBot).ToList();
        foreach (ConnectedPlayer player in m_Players.Where(player => !IsIn(players, player)))
        {
            log.Write(Texts.Left(player));
        }

        foreach (ConnectedPlayer player in players.Where(player => !IsIn(m_Players, player)))
        {
            log.Write(Texts.Joined(player));
        }

        if (map != m_Map)
        {
            log.Write(Texts.MapIs(map));
        }

        (m_Players, m_Map) = (players, map);
        WarnIfSlow();
    }

    private static bool IsIn(IReadOnlyList<ConnectedPlayer> players, ConnectedPlayer wanted) =>
        players.Any(player => player.Entry.PlayerId == wanted.Entry.PlayerId && player.Entry.Name == wanted.Entry.Name);

    private void WarnIfSlow()
    {
        ServerStatus status = host.Status;
        int tickRate = host.Settings.TickRate;
        long skipped = status.LateTicks - m_LateTicks;
        bool slow = status.AverageTickMilliseconds > 1000.0 / tickRate || skipped > tickRate / 4;
        m_LateTicks = status.LateTicks;
        // A short jerk is normal, for example while another map is loading or when the first players join.
        m_SlowInARow = slow ? m_SlowInARow + 1 : 0;
        if (m_SlowInARow >= SlowLooks && (m_LastWarning == 0 || Stopwatch.GetElapsedTime(m_LastWarning).TotalSeconds > WarningPauseSeconds))
        {
            m_LastWarning = Stopwatch.GetTimestamp();
            log.Write(Texts.Slow(status, tickRate, skipped));
        }
    }
}
