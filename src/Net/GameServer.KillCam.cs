using System.Linq;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <summary>
/// Tells the dead who it was, with what is not known otherwise. The pictures are in the snapshots everybody has got already,
/// so the server only decides whether they may be watched.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Whoever watches comes back later, but nobody can stay away for longer than this.</summary>
    private const float LongestWatchSeconds = 8;

    /// <summary>An older kill has nothing to do with the end of the round.</summary>
    private const float FinalKillSeconds = 3;

    private KillCamMessage? m_LastKill;

    private void TellKill(Session victim, Session? killer, string? weaponId)
    {
        if (killer is null || killer == victim || Settings.KillCam == KillCam.Off)
        {
            return;
        }

        var message = new KillCamMessage(
            Tick, killer.PlayerId, victim.PlayerId, weaponId is null ? byte.MaxValue : m_Weapons.NumberOf(weaponId), (ushort)System.Math.Clamp(killer.Health, 0, ushort.MaxValue),
            Vector3.Distance(killer.State.Position, victim.State.Position), false);
        m_LastKill = message;
        bool friends = m_Sessions.Values.Any(session => session != victim && session.Alive && session.Team == victim.Team);
        if (KillCam.MayWatch(Settings.KillCam, m_Mode.HasTeams ? victim.Team : (byte)0, friends, m_Mode.Respawn, m_Mode.Secret))
        {
            victim.WatchEndTick = Tick + (uint)(LongestWatchSeconds * Settings.TickRate);
            SendTo(victim, message);
        }
    }

    /// <summary>Shows everybody the kill that has decided a round or a match.</summary>
    public void ShowFinalKill()
    {
        if (m_LastKill is KillCamMessage last && Settings.KillCam != KillCam.Off && Tick - last.Tick < FinalKillSeconds * Settings.TickRate)
        {
            SendToAll(last with { Final = true });
        }

        m_LastKill = null;
    }

    private bool IsWatching(Session session) => session.Watching && Tick < session.WatchEndTick;
}
