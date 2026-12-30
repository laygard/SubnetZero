using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>How many of the kills of bots with bullets are headshots.</summary>
internal static class HeadshotTests
{
    private static readonly (string Name, int Level)[] m_Levels = [("beginner", BotSkill.Beginner), ("easy", 0), ("medium", 1), ("hard", 2), ("hardcore", BotSkill.Hardcore)];

    /// <summary>Prints a table for all levels, with the usual weapons of the bots.</summary>
    public static void Measure(double minutes)
    {
        string[] maps = ["base:borgo", "base:arena", "base:fischerdorf"];
        var jobs = m_Levels.SelectMany(level => maps.Select(map => (level.Level, Map: map))).ToList();
        var results = new Count[jobs.Count];
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, i => results[i] = Play(jobs[i].Level, jobs[i].Map, minutes));
        foreach ((string name, int level) in m_Levels)
        {
            List<Count> here = [.. results.Where((_, i) => jobs[i].Level == level)];
            (int kills, int heads) = (here.Sum(count => count.Kills), here.Sum(count => count.Heads));
            (long shots, long hits, long headHits) = (here.Sum(count => count.Shots), here.Sum(count => count.Hits), here.Sum(count => count.HeadHits));
            Console.WriteLine($"{name,-9} kills {kills,5}, by headshot {Percent(heads, kills),5:F1} %   shots that hit {Percent(hits, shots),5:F1} %, of these at the head {Percent(headHits, hits),5:F1} %");
        }
    }

    [Test]
    public static void MostKillsOfBotsAreNoHeadshots()
    {
        // Before 0.15.0 it was about 37 % for easy bots and 64 % for hard ones, half of it by accident: they aimed at the chest and the weapon climbed.
        string[] maps = ["base:borgo", "base:arena", "base:fischerdorf"];
        foreach ((int level, double most) in new[] { (0, 25.0), (2, 40.0) })
        {
            var results = new Count[maps.Length];
            Parallel.For(0, maps.Length, i => results[i] = Play(level, maps[i], 5));
            (int kills, int heads) = (results.Sum(count => count.Kills), results.Sum(count => count.Heads));
            Console.WriteLine($"        level {level}: {heads} of {kills} kills are headshots");
            Check.That(kills > 100 && Percent(heads, kills) < most, $"level {level}: {heads} of {kills}");
        }
    }

    private static double Percent(long part, long all) => 100.0 * part / Math.Max(1, all);

    private static Count Play(int level, string map, double minutes)
    {
        var counter = new Counter();
        var settings = new GameSettings { ModeId = "base:team_deathmatch", MapId = map, Bots = 10, BotSkill = level, KillLimit = 0, TimeLimitSeconds = 0, MaxPlayers = 32 };
        using var server = new GameServer(settings, TestMatch.BaseContent, new FakeSocket(), code: [("test", counter)]) { BotsWithoutPlayers = true };
        BotTests.Run(server, minutes * 60);
        List<WeaponStatistic> guns = [.. server.GetStatistics().Where(entry => Counter.Guns.Contains(entry.Id))];
        return new Count(counter.Kills, counter.Heads, guns.Sum(entry => entry.Shots), guns.Sum(entry => entry.Hits), guns.Sum(entry => entry.Headshots));
    }

    private readonly record struct Count(int Kills, int Heads, long Shots, long Hits, long HeadHits);

    private sealed class Counter : IServerMod
    {
        public static HashSet<string> Guns { get; } =
            [.. TestMatch.BaseContent.Weapons.All.Where(weapon => weapon is { Class: not WeaponClass.Melee, Projectile: null, IsGrenade: false }).Select(weapon => weapon.Id)];

        public int Kills { get; private set; }
        public int Heads { get; private set; }

        public void Start(IServerModContext game) => game.On("PlayerDeath", death =>
        {
            if (death["killer"] is not null && death["weapon"] is string weapon && Guns.Contains(weapon))
            {
                Kills++;
                Heads += death["headshot"] is true ? 1 : 0;
            }
        });
    }
}
