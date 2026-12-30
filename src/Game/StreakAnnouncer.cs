using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Calls out the own kills in a row. Waits for the joke of a headshot, and one call does not talk over another.</summary>
public sealed partial class StreakAnnouncer : Node
{
    public const int Off = 0;
    public const int OnlyText = 1;
    public const int Voice = 2;

    // Until here the words are spoken. What follows is only the echo.
    private const double SpokenSeconds = 1.6;
    private const double MonsterSeconds = 2.5;
    private const double AfterKill = 0.2;
    private const double LongestWait = 0.8;
    private const float Volume = -4;

    private static readonly string[] m_NameKeys =
    [
        "streak.double_kill", "streak.multi_kill", "streak.ultra_kill", "streak.monster_kill",
        "streak.killing_spree", "streak.rampage", "streak.dominating", "streak.unstoppable", "streak.godlike",
    ];

    // Another file stops whatever a player still plays. With two of them the echo of the last call stays.
    private readonly AudioStreamPlayer[] m_Players = [new() { VolumeDb = Volume }, new() { VolumeDb = Volume }];
    private readonly List<(StreakCall Call, double Due)> m_Waiting = [];
    private double m_Now;
    private double m_FreeAt;
    private StreakCall m_Last;
    private int m_Next;

    /// <summary>The voice begins, or would begin if only the text is wanted.</summary>
    public event Action<StreakCall>? Called;

    /// <summary>Null while no sounds are wanted.</summary>
    public Func<StreakCall, AudioStream?>? SoundOf { get; set; }

    public static string FileOf(StreakCall call) => $"base:assets/sounds/{m_NameKeys[(int)call].Replace('.', '_')}.ogg";

    public static IReadOnlyList<string> AllFiles { get; } = [.. Enum.GetValues<StreakCall>().Select(FileOf)];

    public static string TextOf(StreakCall call) => Loca.Text(m_NameKeys[(int)call]);

    public override void _Ready()
    {
        foreach (AudioStreamPlayer player in m_Players)
        {
            AddChild(player);
        }
    }

    /// <param name="busySeconds">How long another sound of the same kill still plays.</param>
    public void Announce(IEnumerable<StreakCall> calls, double busySeconds)
    {
        double due = m_Now + Math.Clamp(busySeconds, AfterKill, LongestWait);
        foreach (StreakCall call in calls)
        {
            // Three at once with a grenade are one triple and not a list.
            m_Waiting.RemoveAll(entry => KillStreaks.IsChain(entry.Call) == KillStreaks.IsChain(call));
            m_Waiting.Add((call, due));
        }

        // What happens quickly is old the soonest, so it comes first.
        m_Waiting.Sort((a, b) => a.Call.CompareTo(b.Call));
    }

    public void Clear() => m_Waiting.Clear();

    public override void _Process(double delta)
    {
        m_Now += delta;
        if (m_Waiting.Count == 0)
        {
            return;
        }

        (StreakCall call, double due) = m_Waiting[0];
        bool replaces = KillStreaks.IsChain(call) && KillStreaks.IsChain(m_Last);
        if (m_Now < due || (m_Now < m_FreeAt && !replaces))
        {
            return;
        }

        m_Waiting.RemoveAt(0);
        if (replaces)
        {
            m_Players[1 - m_Next].Stop();
        }

        (m_Last, m_FreeAt) = (call, m_Now + (call == StreakCall.MonsterKill ? MonsterSeconds : SpokenSeconds));
        if (SoundOf?.Invoke(call) is AudioStream sound)
        {
            m_Players[m_Next].Stream = sound;
            m_Players[m_Next].Play();
            m_Next = 1 - m_Next;
        }

        Called?.Invoke(call);
    }
}
