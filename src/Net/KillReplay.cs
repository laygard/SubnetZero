using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Net;

/// <summary>What the host allows, see <see cref="Core.GameSettings.KillCam"/>.</summary>
public static class KillCam
{
    public const int Off = 0;

    /// <summary>Not as long as somebody of the own team could be told about it.</summary>
    public const int Fair = 1;
    public const int Always = 2;

    /// <summary>
    /// A replay shows where an opponent is who may still be alive. With a quick return that is over soon, with rounds it would help the
    /// friends who go on playing. Where the roles are secret it would tell everything.
    /// </summary>
    /// <param name="team">0 if there are no teams.</param>
    public static bool MayWatch(int rule, byte team, bool friendsAlive, bool respawn, bool secret) =>
        rule != Off && !secret && (respawn || rule == Always || (team != 0 && !friendsAlive));
}

/// <summary>Something that has happened during the recorded time: a shot, a hit or an explosion.</summary>
public readonly record struct RecordedEvent(uint Tick, GameEvent? Event, ExplosionMessage? Blast);

/// <summary>The last seconds as the server has sent them. Nothing is asked for in addition.</summary>
public sealed class ReplayRecorder(int tickRate)
{
    /// <summary>A replay reads while it goes on, so there has to be more than it shows.</summary>
    private const int Seconds = 14;

    private readonly List<(uint Tick, Dictionary<ushort, PlayerSnapshot> Players)> m_Frames = [];
    private readonly List<RecordedEvent> m_Events = [];

    public int TickRate => tickRate;

    public void Add(uint tick, IEnumerable<PlayerSnapshot> players)
    {
        int index = m_Frames.Count;
        while (index > 0 && m_Frames[index - 1].Tick > tick)
        {
            index--;
        }

        // Large matches come in several packets.
        if (index == 0 || m_Frames[index - 1].Tick != tick)
        {
            m_Frames.Insert(index, (tick, []));
            index++;
        }

        foreach (PlayerSnapshot player in players)
        {
            m_Frames[index - 1].Players[player.PlayerId] = player;
        }

        long oldest = m_Frames[^1].Tick - ((long)Seconds * tickRate);
        m_Frames.RemoveAll(frame => frame.Tick < oldest);
        m_Events.RemoveAll(item => item.Tick < oldest);
    }

    public void Add(in RecordedEvent item) => m_Events.Add(item);

    public void Clear()
    {
        m_Frames.Clear();
        m_Events.Clear();
    }

    /// <summary>Everybody at one moment, blended between two snapshots.</summary>
    public IReadOnlyList<PlayerSnapshot> At(double tick)
    {
        int index = m_Frames.FindLastIndex(frame => frame.Tick <= tick);
        if (index < 0)
        {
            return [];
        }

        (uint earlier, Dictionary<ushort, PlayerSnapshot> players) = m_Frames[index];
        if (index == m_Frames.Count - 1)
        {
            return [.. players.Values];
        }

        (uint later, Dictionary<ushort, PlayerSnapshot> next) = m_Frames[index + 1];
        float share = (float)((tick - earlier) / (later - earlier));
        return [.. players.Values.Select(player => next.TryGetValue(player.PlayerId, out PlayerSnapshot after) ? player.Towards(after, share) : player)];
    }

    public IReadOnlyList<RecordedEvent> Between(double from, double to) => [.. m_Events.Where(item => item.Tick > from && item.Tick <= to).OrderBy(item => item.Tick)];

    /// <summary>Since when somebody has been alive without a break, at most as far back as wanted. Null if the player was dead at that time.</summary>
    public uint? AliveSince(ushort playerId, uint tick, double notBefore)
    {
        uint? since = null;
        for (int i = m_Frames.Count - 1; i >= 0 && m_Frames[i].Tick >= notBefore; i--)
        {
            if (m_Frames[i].Tick > tick)
            {
                continue;
            }

            if (!m_Frames[i].Players.TryGetValue(playerId, out PlayerSnapshot player) || !player.Alive)
            {
                break;
            }

            since = m_Frames[i].Tick;
        }

        return since;
    }
}

/// <summary>One kill once more, from the view of the killer. Around the shot the time goes slowly.</summary>
public sealed class KillReplay
{
    private const double LeadSeconds = 3.4;

    /// <summary>Between two rounds there is less time.</summary>
    private const double FinalLeadSeconds = 2.4;
    private const double AfterSeconds = 0.6;
    private const double SlowSeconds = 0.25;
    private const double SlowSpeed = 0.3;

    private readonly ReplayRecorder m_Recorder;
    private readonly double m_End;

    private KillReplay(ReplayRecorder recorder, KillCamMessage kill, double start)
    {
        m_Recorder = recorder;
        Kill = kill;
        Position = start;
        m_End = kill.Tick + (AfterSeconds * recorder.TickRate);
    }

    public KillCamMessage Kill { get; }

    /// <summary>The moment that is shown, in ticks of the server.</summary>
    public double Position { get; private set; }

    public bool IsOver => Position >= m_End;

    public double Speed => Math.Abs(Position - Kill.Tick) < SlowSeconds * m_Recorder.TickRate ? SlowSpeed : 1;

    public IReadOnlyList<PlayerSnapshot> Players => m_Recorder.At(Position);

    /// <summary>Null if there is nothing worth showing, for example because the killer has died before.</summary>
    public static KillReplay? Create(ReplayRecorder recorder, KillCamMessage kill)
    {
        double wanted = kill.Tick - ((kill.Final ? FinalLeadSeconds : LeadSeconds) * recorder.TickRate);
        // Not beyond the start of the killer, who was somewhere else before.
        return recorder.AliveSince(kill.KillerId, kill.Tick, wanted) is uint since && since < kill.Tick ? new KillReplay(recorder, kill, since) : null;
    }

    /// <summary>Goes on and returns what has happened in the meantime.</summary>
    public IReadOnlyList<RecordedEvent> Advance(double seconds)
    {
        double before = Position;
        // In small steps, so that a slow computer does not miss the slow part.
        while (seconds > 0 && !IsOver)
        {
            double step = Math.Min(seconds, 1.0 / m_Recorder.TickRate);
            Position += step * Speed * m_Recorder.TickRate;
            seconds -= step;
        }

        return m_Recorder.Between(before, Position);
    }
}
