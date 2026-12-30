using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>How dangerous bots are: headshots, grenades, and how much time somebody has after the first hit.</summary>
internal static class BotDangerTests
{
    private const int Bots = 10;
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
            var all = here.Select(count => count.All).ToList();
            double lives = maps.Length * Bots * minutes;
            List<double> times = [.. all.SelectMany(counter => counter.SecondsToKill).Order()];
            int thrown = all.Sum(counter => counter.Thrown);
            Console.WriteLine($"{name,-9} grenades per bot and minute {thrown / lives:F2}, hits of others per grenade {all.Sum(counter => counter.GrenadeHits) / Math.Max(1.0, thrown):F2} with {all.Sum(counter => counter.GrenadeDamage) / Math.Max(1.0, thrown):F0} damage, kills by grenade {Percent(all.Sum(counter => counter.GrenadeKills), all.Sum(counter => counter.AllKills)):F1} %, within 5 s after a team mate {Percent(all.Sum(counter => counter.Together), thrown):F0} %; kills per bot and minute {all.Sum(counter => counter.AllKills) / lives:F2}, first hit to death {(times.Count == 0 ? 0 : times[times.Count / 2]):F2} s");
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

    [Test]
    public static void ATeamDoesNotThrowSeveralGrenadesAtOnce()
    {
        // Before 0.15.0 an easy bot threw 1.7 grenades per minute, half of them within five seconds after a team mate.
        Count easy = Play(0, "base:arena", 5);
        Count medium = Play(1, "base:arena", 5);
        Count hardcore = Play(BotSkill.Hardcore, "base:arena", 5);
        Console.WriteLine($"        thrown by {Bots} bots in 5 minutes: easy {easy.All.Thrown}, medium {medium.All.Thrown}, hardcore {hardcore.All.Thrown}; together {easy.All.Together}, {medium.All.Together}, {hardcore.All.Together}");
        Check.That(easy.All.Thrown is > 0 and < 30 && medium.All.Thrown is > 0 and < 40, "too many or none");
        Check.That(hardcore.All.Thrown > medium.All.Thrown, "hardcore throws more");
        Check.That(easy.All.Together == 0 && medium.All.Together == 0, "several at once");
    }

    private static double Percent(long part, long all) => 100.0 * part / Math.Max(1, all);

    private static Count Play(int level, string map, double minutes)
    {
        var counter = new Counter();
        var settings = new GameSettings { ModeId = "base:team_deathmatch", MapId = map, Bots = Bots, BotSkill = level, KillLimit = 0, TimeLimitSeconds = 0, MaxPlayers = 32 };
        using var server = new GameServer(settings, TestMatch.BaseContent, new FakeSocket(), code: [("test", counter)]) { BotsWithoutPlayers = true };
        BotTests.Run(server, minutes * 60);
        List<WeaponStatistic> guns = [.. server.GetStatistics().Where(entry => Counter.Guns.Contains(entry.Id))];
        return new Count(counter.Kills, counter.Heads, guns.Sum(entry => entry.Shots), guns.Sum(entry => entry.Hits), guns.Sum(entry => entry.Headshots), counter);
    }

    private readonly record struct Count(int Kills, int Heads, long Shots, long Hits, long HeadHits, Counter All);

    private sealed class Counter : IServerMod
    {
        public static HashSet<string> Guns { get; } =
            [.. TestMatch.BaseContent.Weapons.All.Where(weapon => weapon is { Class: not WeaponClass.Melee, Projectile: null, IsGrenade: false }).Select(weapon => weapon.Id)];

        private static readonly HashSet<string> m_Grenades = [.. TestMatch.BaseContent.Weapons.All.Where(weapon => weapon.IsGrenade).Select(weapon => weapon.Id)];

        private readonly Dictionary<ushort, double> m_FirstHit = [];
        private readonly Dictionary<int, double> m_LastThrow = [];

        public int Kills { get; private set; }
        public int Heads { get; private set; }
        public int AllKills { get; private set; }
        public int Thrown { get; private set; }

        /// <summary>Thrown shortly after a grenade of the same team.</summary>
        public int Together { get; private set; }
        public int GrenadeHits { get; private set; }
        public double GrenadeDamage { get; private set; }
        public int GrenadeKills { get; private set; }

        /// <summary>From the first hit by anybody to the death, if nothing but bullets was involved at the end.</summary>
        public List<double> SecondsToKill { get; } = [];

        public void Start(IServerModContext game)
        {
            game.On("WeaponFired", shot =>
            {
                if (shot["player"] is IScriptPlayer player && shot["weapon"] is string weapon && m_Grenades.Contains(weapon))
                {
                    Thrown++;
                    Together += game.World.Time - m_LastThrow.GetValueOrDefault(player.Team, double.MinValue) < 5 ? 1 : 0;
                    m_LastThrow[player.Team] = game.World.Time;
                }
            });
            game.On("PlayerDamage", hit =>
            {
                if (hit["victim"] is IScriptPlayer victim && hit["attacker"] is IScriptPlayer attacker && victim.Id != attacker.Id)
                {
                    m_FirstHit.TryAdd(victim.Id, game.World.Time);
                    if (hit["weapon"] is string weapon && m_Grenades.Contains(weapon))
                    {
                        GrenadeHits++;
                        GrenadeDamage += hit.Number ?? 0;
                    }
                }
            });
            game.On("PlayerDeath", death =>
            {
                var victim = (IScriptPlayer)death["victim"]!;
                bool hit = m_FirstHit.Remove(victim.Id, out double since);
                if (death["killer"] is not IScriptPlayer killer || killer.Id == victim.Id || death["weapon"] is not string weapon)
                {
                    return;
                }

                AllKills++;
                GrenadeKills += m_Grenades.Contains(weapon) ? 1 : 0;
                if (Guns.Contains(weapon))
                {
                    Kills++;
                    Heads += death["headshot"] is true ? 1 : 0;
                    if (hit)
                    {
                        SecondsToKill.Add(game.World.Time - since);
                    }
                }
            });
        }
    }
}
