using System;
using System.Collections.Generic;
using System.Linq;

namespace SubnetZero.Net;

/// <summary>The titles at the end of an evening, in the order in which they are shown. The best one comes last.</summary>
public enum AwardKind : byte
{
    SelfHits,
    Falls,
    Drownings,
    TeamHits,
    Deaths,
    KilledByBots,
    Wasted,
    Still,
    Runner,
    Broken,
    FavouriteVictim,
    Melee,
    Grenades,
    Accuracy,
    FarthestKill,
    Streak,
    Headshots,
    Kills,

    /// <summary>For whoever has nothing else.</summary>
    Present,
    Champion,
}

/// <param name="Other">The second person of the title, or empty.</param>
public sealed record EveningAward(AwardKind Kind, string Name, string Other, int Value);

public sealed record EveningRow(string Name, ushort Matches, ushort Wins, ushort Kills, ushort Deaths);

/// <summary>Everything that is shown at the end of an evening.</summary>
public sealed record EveningSummary(int Matches, int Minutes, IReadOnlyList<EveningRow> Rows, IReadOnlyList<EveningAward> Awards);

/// <summary>Finds out who gets which title. A title always goes to somebody who really has the highest number.</summary>
public static class EveningAwards
{
    /// <summary>As many as fit on the screen.</summary>
    public const int Most = 12;

    /// <summary>The table has as much room.</summary>
    public const int MostRows = 14;

    private const double LeastShots = 60;
    private const double LeastAliveSeconds = 120;

    /// <summary>The most amusing ones first. They are the last ones to be left out.</summary>
    private static readonly Rule[] m_Rules =
    [
        new(AwardKind.Champion, 1, tally => tally[Deed.Wins]),
        new(AwardKind.SelfHits, 2, tally => tally[Deed.SelfHits]),
        new(AwardKind.Falls, 1, tally => tally[Deed.Falls]),
        new(AwardKind.Drownings, 1, tally => tally[Deed.Drownings]),
        new(AwardKind.TeamHits, 3, tally => tally[Deed.TeamHits]),
        new(AwardKind.Kills, 5, tally => tally[Deed.Kills]),
        new(AwardKind.Headshots, 3, tally => tally[Deed.Headshots]),
        new(AwardKind.Deaths, 5, tally => tally[Deed.Deaths]),
        new(AwardKind.Melee, 2, tally => tally[Deed.MeleeKills]),
        new(AwardKind.Still, 30, tally => tally[Deed.AliveSeconds] < LeastAliveSeconds ? 0 : 100 * tally[Deed.StillSeconds] / tally[Deed.AliveSeconds]),
        new(AwardKind.Broken, 15, tally => tally[Deed.Broken]),
        new(AwardKind.Grenades, 2, tally => tally[Deed.GrenadeKills]),
        new(AwardKind.Streak, 4, tally => tally[Deed.LongestStreak]),
        new(AwardKind.FarthestKill, 25, tally => tally[Deed.FarthestKill]),
        new(AwardKind.Accuracy, 10, tally => tally[Deed.Shots] < LeastShots ? 0 : Math.Min(100, 100 * tally[Deed.ShotHits] / tally[Deed.Shots])),
        new(AwardKind.Wasted, 150, tally => tally[Deed.Shots] - tally[Deed.ShotHits]),
        new(AwardKind.Runner, 1000, tally => tally[Deed.Meters]),
        new(AwardKind.KilledByBots, 5, tally => tally[Deed.KilledByBots]),
    ];

    /// <param name="players">By a key that stays the same for a person.</param>
    public static EveningSummary Summarize(IReadOnlyDictionary<string, Tally> players, int matches, double seconds)
    {
        // Whoever has only looked in for a moment does not have to get a title.
        List<(string Key, Tally Tally)> ranked = [.. players.Where(entry => entry.Value[Deed.Matches] > 0 || entry.Value[Deed.AliveSeconds] > 0)
            .OrderByDescending(entry => entry.Value[Deed.Wins]).ThenByDescending(entry => entry.Value[Deed.Kills]).ThenBy(entry => entry.Value[Deed.Deaths])
            .ThenBy(entry => entry.Value.Name, StringComparer.Ordinal).Select(entry => (entry.Key, entry.Value))];
        List<(string Key, EveningAward Award)> found = Give(ranked, players);
        List<(string Key, EveningAward Award)> chosen = [];
        // Everybody gets one before anybody gets the next one.
        for (int round = 0; found.Count > 0 && chosen.Count < Most; round++)
        {
            List<(string Key, EveningAward Award)> next = [.. found.GroupBy(entry => entry.Key).Select(group => group.First()).Take(Most - chosen.Count)];
            chosen.AddRange(next);
            found.RemoveAll(next.Contains);
            if (round == 0)
            {
                chosen.AddRange(ranked.Where(entry => entry.Tally[Deed.Matches] > 0 && chosen.All(other => other.Key != entry.Key)).Take(Most - chosen.Count)
                    .Select(entry => (entry.Key, new EveningAward(AwardKind.Present, entry.Tally.Name, "", Whole(entry.Tally[Deed.Matches])))).ToList());
            }
        }

        return new EveningSummary(matches, (int)Math.Ceiling(seconds / 60),
            [.. ranked.Take(MostRows).Select(entry => new EveningRow(entry.Tally.Name, Small(entry.Tally[Deed.Matches]), Small(entry.Tally[Deed.Wins]), Small(entry.Tally[Deed.Kills]), Small(entry.Tally[Deed.Deaths])))],
            [.. chosen.Select(entry => entry.Award).OrderBy(award => award.Kind)]);
    }

    /// <summary>Every title that somebody has earned, the most amusing ones first.</summary>
    private static List<(string Key, EveningAward Award)> Give(List<(string Key, Tally Tally)> ranked, IReadOnlyDictionary<string, Tally> players)
    {
        List<(string Key, EveningAward Award)> found = [];
        foreach (Rule rule in m_Rules)
        {
            double best = ranked.Select(entry => rule.Value(entry.Tally)).DefaultIfEmpty().Max();
            if (best < rule.Least)
            {
                continue;
            }

            // Several with the same number: whoever has fewer titles, except for the champion, where the kills decide.
            IEnumerable<(string Key, Tally Tally)> equal = ranked.Where(entry => rule.Value(entry.Tally) == best);
            (string key, Tally tally) = rule.Kind == AwardKind.Champion ? equal.First() : equal.MinBy(entry => found.Count(other => other.Key == entry.Key));
            found.Add((key, new EveningAward(rule.Kind, tally.Name, "", Whole(best))));
        }

        const int LeastOften = 4;
        (string Key, Tally Tally, string Victim, int Kills) hunter = ranked.SelectMany(entry => entry.Tally.Victims.Where(victim => players.ContainsKey(victim.Key))
            .Select(victim => (entry.Key, entry.Tally, Victim: victim.Key, Kills: victim.Value))).OrderByDescending(entry => entry.Kills).FirstOrDefault();
        if (hunter.Kills >= LeastOften)
        {
            // The title belongs to the one who was hunted.
            found.Insert(Math.Min(found.Count, 5), (hunter.Victim, new EveningAward(AwardKind.FavouriteVictim, players[hunter.Victim].Name, hunter.Tally.Name, hunter.Kills)));
        }

        return found;
    }

    private static int Whole(double value) => (int)Math.Clamp(Math.Floor(value + 0.001), 0, int.MaxValue);

    private static ushort Small(double value) => (ushort)Math.Clamp(value, 0, ushort.MaxValue);

    private sealed record Rule(AwardKind Kind, double Least, Func<Tally, double> Value);
}
