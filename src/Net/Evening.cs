using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SubnetZero.Net;

/// <summary>What is counted for each person over a whole evening. The names are written to a file.</summary>
public enum Deed
{
    Matches,
    Wins,
    Kills,
    Deaths,
    Headshots,

    /// <summary>Own grenades and own fire, not counting that one goes on burning.</summary>
    SelfHits,
    Falls,
    Drownings,
    TeamHits,

    /// <summary>Of weapons that shoot, not of blades and grenades.</summary>
    Shots,
    ShotHits,
    MeleeKills,
    GrenadeKills,

    /// <summary>Meters of the farthest kill. The largest value counts, not the sum.</summary>
    FarthestKill,

    /// <summary>Kills in one life. The largest value counts as well.</summary>
    LongestStreak,
    Meters,
    Broken,
    StillSeconds,
    AliveSeconds,
    KilledByBots,
}

/// <summary>What one person has done, in one match or in all of them.</summary>
public sealed class Tally
{
    public string Name { get; set; } = "";
    public Dictionary<Deed, double> Deeds { get; init; } = [];

    /// <summary>How often this person has killed somebody else, by the key of the other one. Without bots.</summary>
    public Dictionary<string, int> Victims { get; init; } = [];

    private int m_Streak;

    public double this[Deed deed] => Deeds.GetValueOrDefault(deed);

    public void Add(Deed deed, double amount = 1) => Deeds[deed] = IsRecord(deed) ? Math.Max(this[deed], amount) : this[deed] + amount;

    public void Kill()
    {
        Add(Deed.Kills);
        Add(Deed.LongestStreak, ++m_Streak);
    }

    public void Die()
    {
        Add(Deed.Deaths);
        m_Streak = 0;
    }

    public void Add(Tally other)
    {
        Name = other.Name;
        foreach ((Deed deed, double amount) in other.Deeds)
        {
            Add(deed, amount);
        }

        foreach ((string victim, int kills) in other.Victims)
        {
            Victims[victim] = Victims.GetValueOrDefault(victim) + kills;
        }
    }

    private static bool IsRecord(Deed deed) => deed is Deed.FarthestKill or Deed.LongestStreak;
}

/// <summary>
/// Counts what everybody does over many matches, whatever the mode and the map are. Bots are not counted.
/// Belongs to the thread of the server. Outlives a single <see cref="GameServer"/>, because every change of the mode begins a new one.
/// </summary>
public sealed class Evening
{
    /// <summary>After such a long pause it is another evening.</summary>
    private static readonly TimeSpan m_LongestPause = TimeSpan.FromHours(6);

    private readonly string? m_Path;
    private readonly Action<string>? m_Log;
    private readonly Func<DateTime> m_Clock;
    private Dictionary<string, Tally> m_Match = [];
    private Dictionary<string, Tally> m_Total = [];
    private DateTime? m_LastPlayed;

    /// <param name="path">Where it is kept, so that the evening goes on after the game was closed. Null keeps it only in memory.</param>
    public Evening(string? path = null, Action<string>? log = null, Func<DateTime>? clock = null)
    {
        m_Path = path;
        m_Log = log;
        m_Clock = clock ?? (() => DateTime.UtcNow);
        Load();
    }

    /// <summary>Matches that were played to their end.</summary>
    public int Matches { get; private set; }

    public double Seconds { get; private set; }

    public Tally Of(string key, string name)
    {
        if (!m_Match.TryGetValue(key, out Tally? tally))
        {
            m_Match[key] = tally = new Tally();
        }

        tally.Name = name;
        return tally;
    }

    /// <param name="players">Everybody who is there at the end.</param>
    public void FinishMatch(IEnumerable<(string Key, string Name, bool Won)> players)
    {
        ForgetOld();
        foreach ((string key, string name, bool won) in players)
        {
            Tally tally = Of(key, name);
            tally.Add(Deed.Matches);
            if (won)
            {
                tally.Add(Deed.Wins);
            }
        }

        // Of a match among bots nobody wants to know.
        Matches += m_Match.Count > 0 ? 1 : 0;
        CloseMatch();
    }

    /// <summary>Also for a match that somebody has ended early: what was done in it counts.</summary>
    public void CloseMatch()
    {
        if (m_Match.Count == 0)
        {
            return;
        }

        ForgetOld();
        Seconds += m_Match.Values.Max(tally => tally[Deed.AliveSeconds]);
        Merge(m_Match, m_Total);
        m_Match = [];
        Save();
    }

    public void Reset()
    {
        (m_Match, m_Total, Matches, Seconds, m_LastPlayed) = ([], [], 0, 0, null);
        Save();
    }

    /// <param name="withMatch">Whether the running match counts already. Not while it is a secret who has killed whom.</param>
    public IReadOnlyDictionary<string, Tally> Count(bool withMatch)
    {
        var all = new Dictionary<string, Tally>();
        Merge(m_Total, all);
        if (withMatch)
        {
            Merge(m_Match, all);
        }

        return all;
    }

    private void ForgetOld()
    {
        DateTime now = m_Clock();
        if (now - m_LastPlayed > m_LongestPause)
        {
            (m_Total, Seconds, Matches) = ([], 0, 0);
        }

        m_LastPlayed = now;
    }

    private static void Merge(Dictionary<string, Tally> from, Dictionary<string, Tally> into)
    {
        foreach ((string key, Tally tally) in from)
        {
            if (!into.TryGetValue(key, out Tally? sum))
            {
                into[key] = sum = new Tally();
            }

            sum.Add(tally);
        }
    }

    private void Load()
    {
        try
        {
            if (m_Path is not null && File.Exists(m_Path) && JsonSerializer.Deserialize<Stored>(File.ReadAllText(m_Path)) is { Players: not null } stored
                && m_Clock() - stored.LastPlayed <= m_LongestPause)
            {
                (m_Total, Matches, Seconds, m_LastPlayed) = (stored.Players, stored.Matches, stored.Seconds, stored.LastPlayed);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            // Not worth keeping anybody from playing.
            m_Log?.Invoke($"The evening cannot be continued: {exception.Message}");
        }
    }

    private void Save()
    {
        if (m_Path is null)
        {
            return;
        }

        try
        {
            // Never leaves half a file behind.
            string unfinished = $"{m_Path}.new";
            File.WriteAllText(unfinished, JsonSerializer.Serialize(new Stored(m_LastPlayed ?? m_Clock(), Matches, Seconds, m_Total)));
            File.Move(unfinished, m_Path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            m_Log?.Invoke($"The evening cannot be saved: {exception.Message}");
        }
    }

    private sealed record Stored(DateTime LastPlayed, int Matches, double Seconds, Dictionary<string, Tally> Players);
}
