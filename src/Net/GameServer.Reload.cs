using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>Changing the mods: after a match this server ends, and a new one with the same players continues.</summary>
public sealed partial class GameServer
{
    private readonly List<Session> m_Early = [];
    private readonly long m_Created = Stopwatch.GetTimestamp();
    private volatile bool m_ReloadAfterMatch;

    /// <summary>So many players are on their way. The match waits for them until the time for loading is over.</summary>
    public int ExpectedPlayers { get; init; }

    /// <summary>The match is over and the owner should replace this server.</summary>
    public bool ReloadRequested { get; private set; }

    /// <summary>Can be called from any thread.</summary>
    public void ReloadAfterMatch() => m_ReloadAfterMatch = true;

    /// <summary>Tells the players when saying goodbye that it goes on in a moment.</summary>
    internal void RequestReload() => ReloadRequested = true;

    /// <summary>A line for everybody. Only from the thread of the server.</summary>
    internal void Announce(string text) => SendToAll(new ChatMessage(text));

    private bool IsWaitingForPlayers() => m_Early.Count < ExpectedPlayers && Stopwatch.GetElapsedTime(m_Created).TotalSeconds < Settings.ModWaitSeconds;

    private void Start()
    {
        m_Started = true;
        m_Scripts.Raise("MatchStart");
        foreach (Session session in m_Early.Where(m_Sessions.ContainsValue).ToList())
        {
            Welcome(session);
        }

        m_Early.Clear();
    }

    /// <summary>Nobody can move yet, but the inputs show that the connection works.</summary>
    private void SkipInputs()
    {
        foreach (Session session in m_Sessions.Values)
        {
            while (session.Inputs.TryDequeue(out var input))
            {
                session.LastProcessedInput = input.Sequence;
            }
        }
    }
}
