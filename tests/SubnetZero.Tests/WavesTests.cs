using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Together against bots: when a wave is beaten or lost, how they grow, and whole matches on every map.</summary>
internal static class WavesTests
{
    private const string Mode = "base:waves";

    [Test]
    public static void EveryWaveIsLargerAndTheLastOneWins()
    {
        FakeWorld world = Start(2, new() { ["waves"] = 3, ["waves_boss"] = 0 });
        var sizes = new List<int>();
        for (int wave = 1; wave <= 3; wave++)
        {
            world.RunUntilPhase("wave", 25);
            sizes.Add(world.GetTeamScore(2));
            Check.That(world.GetTeamScore(1) == 2, "both stand");
            if (wave == 2)
            {
                FakeWorld.FakePlayer fallen = Humans(world)[0];
                world.Kill(fallen, Bots(world)[0]);
                Check.That(world.Phase == "wave" && !fallen.Alive, "one of two is enough");
            }

            Beat(world);
            Check.That(Humans(world).All(player => player.Alive), $"wave {wave}: everybody stands again");
        }

        Check.That(sizes.SequenceEqual([8, 10, 11]), string.Join(", ", sizes));
        Check.That(world.Phase == "result" && world.Winner == 1, $"{world.Phase}, {world.Winner}");
        world.RunUntilPhase("break", 15);
        Check.That(Humans(world)[0].HudLines["base:wave"] == "waves.wave_of|1|3", "the next match begins with the first wave");
        Done(world);
    }

    [Test]
    public static void AWaveIsLostWhenAllAreDownAndComesAgain()
    {
        FakeWorld world = Start(2, new() { ["waves_tries"] = 2 });
        world.RunUntilPhase("wave", 25);
        Beat(world);
        for (int attempt = 1; attempt <= 2; attempt++)
        {
            world.RunUntilPhase("wave", 30);
            Check.That(Humans(world)[0].HudLines["base:wave"] == "waves.wave_of|2|10", "still the second wave");
            foreach (FakeWorld.FakePlayer player in Humans(world))
            {
                world.Kill(player, null);
            }

            Check.That(world.Phase == (attempt == 1 ? "wave_lost" : "result"), $"attempt {attempt}: {world.Phase}");
        }

        Check.That(world.Winner == 2 && world.Banners.Last() == "waves.all_down_over|2", world.Banners.Last());
        Done(world);
    }

    [Test]
    public static void WhoeverFallsComesBackWhileSomebodyStands()
    {
        FakeWorld world = Start(2);
        world.RunUntilPhase("wave", 25);
        FakeWorld.FakePlayer fallen = Humans(world)[0];
        world.Kill(fallen, null);
        world.Run(14);
        Check.That(!fallen.Alive && fallen.HudLines["base:back"] == "waves.back|1", fallen.HudLines["base:back"]);
        world.Run(2);
        Check.That(fallen.Alive && fallen.HudLines["base:back"] == "", "back in the same wave");
        Done(world);

        world = Start(2, new() { ["waves_return"] = 0 });
        world.RunUntilPhase("wave", 25);
        world.Kill(Humans(world)[0], null);
        world.Run(60);
        Check.That(!Humans(world)[0].Alive && world.Phase == "wave", "only with the next wave");
        Done(world);
    }

    [Test]
    public static void ThePlaceFallsWhenOnlyBotsAreThere()
    {
        FakeWorld world = Start(1);
        world.RunUntilPhase("wave", 25);
        FakeWorld.FakePlayer player = Humans(world)[0];
        world.Run(3);
        FakeWorld.FakePlayer bot = Bots(world).First(other => other.Alive);
        Vector3 post = world.Markers["base:post"].Position;
        bot.Position = player.Position = post;
        world.Run(30);
        Check.That(world.Markers["base:post"].Status == "waves.safe", "nothing happens while somebody holds it");
        player.Position = post + new Vector3(20, 0, 0);
        world.Run(10);
        Check.That(world.Markers["base:post"].Status is "waves.held|50" or "waves.held|51" or "waves.held|49", world.Markers["base:post"].Status);
        bot.Position = player.Position;
        world.Run(22);
        Check.That(world.Markers["base:post"].Status == "waves.safe", "it recovers");
        bot.Position = post;
        world.RunUntilPhase("wave_lost", 21);
        Check.That(world.Banners.Last() == "waves.taken|2", world.Banners.Last());
        Done(world);
    }

    [Test]
    public static void BotsGetStrongerFromWaveToWave()
    {
        FakeWorld world = Start(1, new() { ["waves"] = 10 });
        var health = new List<double>();
        var skill = new List<double>();
        // From weak to strong, the numbers of the settings are in another order.
        int[] order = [BotSkill.Beginner, 0, 1, 2, BotSkill.Hardcore];
        for (int wave = 1; wave <= 10; wave++)
        {
            world.RunUntilPhase("wave", 25);
            var seen = new List<(int Health, int? Skill, bool Leader)>();
            Beat(world, bot => seen.Add((bot.Health, bot.Skill, bot.Effects.ContainsKey("base:boss"))));
            (int Health, int? Skill, bool Leader)[] usual = [.. seen.Where(bot => !bot.Leader)];
            Check.That(seen.Any(bot => bot.Leader) == (wave % 5 == 0), $"wave {wave}: every fifth has a leader");
            health.Add(usual.Average(bot => bot.Health));
            skill.Add(usual.Average(bot => Array.IndexOf(order, bot.Skill!.Value)));
            Check.That(seen.All(bot => bot.Skill != BotSkill.Hardcore), "never so hard if the host has chosen medium");
        }

        Check.That(health[0] == 60 && health.Zip(health.Skip(1)).All(pair => pair.First < pair.Second), string.Join(", ", health));
        Check.That(skill[0] == 1 && skill[9] > 2.2, string.Join(", ", skill));
        Done(world);
    }

    [Test]
    public static void ComingAndGoingNeverStopsTheMatch()
    {
        FakeWorld world = Start(1);
        world.RunUntilPhase("wave", 25);
        world.Run(3);
        int left = world.GetTeamScore(2);
        world.Leave(Bots(world).First(bot => bot.Alive));
        world.Run(1);
        Check.That(world.GetTeamScore(2) == left, "another one comes for the bot that left");
        FakeWorld.FakePlayer late = world.Join("Late", 1);
        world.Run(6);
        Check.That(late.Alive && late.Team == 1, "joins the running wave");
        foreach (FakeWorld.FakePlayer player in Humans(world))
        {
            world.Leave(player);
        }

        Check.That(world.Phase == "waiting" && Bots(world).All(bot => !bot.Alive), $"nobody is left: {world.Phase}");
        world.Join("New", 1);
        world.RunUntilPhase("break", 2);
        Done(world);
    }

    [Test]
    public static void TheModeSaysHowManyBotsThereAre()
    {
        GameModeInfo mode = TestMatch.BaseContent.Modes[Mode];
        var settings = TestMatch.Defaults with { ModeId = Mode, Bots = 0, Rules = new Dictionary<string, double> { ["waves_at_once"] = 5, ["waves_helpers"] = 2, ["waves_pause"] = 8 } };
        Check.That(MatchInfo.Of(settings, mode, false) is { Bots: 7, BotsFillUp: false }, "the list of servers knows it");
        using var match = new TestMatch(settings);
        TestPlayer a = match.Join("A");
        IScriptWorld world = match.Server;
        match.RunUntil(() => a.Client.Alive && match.Server.BotCount == 7, 12, "the bots");
        Check.That(world.Players.Count(player => player.Team == 1) == 3 && a.Client.Team == 1, "two of them help");
        match.RunUntil(() => world.Phase == "wave", 12, "the first wave");
        match.RunUntil(() => world.Players.Any(player => player.Team == 2 && player.Alive), 5, "an attacker");
        IScriptPlayer enemy = world.Players.First(player => player.Team == 2 && player.Alive);
        Check.That(enemy.Health is 60, $"{enemy.Health}");
        Check.That(world.Players.Where(player => player.Team == 1).All(player => Vector3.Distance(player.Position, enemy.Position) > 10), "does not start next to somebody");
    }

    [Test]
    public static void HelpersCountHalfAndLeaveRoomForAttackers()
    {
        var world = new FakeWorld(Mode, new() { ["waves_helpers"] = 13, ["waves_at_once"] = 12 });
        world.Join("P0", 1);
        // One after the other like on a real server, all of them within the break.
        for (int i = 0; i < 15; i++)
        {
            world.Run(0.3);
            world.JoinBot($"Bot {i}");
        }

        world.RunUntilPhase("wave", 25);
        int helpers = world.Players.Count(player => player.IsBot && player.Team == 1);
        Check.That(helpers == 6 && Bots(world).Length == 9, $"{helpers} help, {Bots(world).Length} attack");
        Check.That(world.Players.Where(player => player.Team == 1).All(player => player.Alive), "all helpers are there");
        Check.That(world.GetTeamScore(2) == 16, $"four for the player and two for each helper: {world.GetTeamScore(2)}");
        Done(world);
    }

    [Test]
    public static void AllHelpersAreThereBeforeTheFirstWave()
    {
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = Mode, Bots = 0, Rules = new Dictionary<string, double> { ["waves_helpers"] = 13, ["waves_pause"] = 8 } });
        IScriptWorld world = match.Server;
        match.Join("A");
        match.RunUntil(() => world.Phase == "wave", 12, "the first wave");
        Check.That(world.Players.Count(player => player.IsBot && player.Team == 1 && player.Alive) == 6, $"{world.GetTeamScore(1)} defenders");
        Check.That(world.GetTeamScore(2) == 16, $"{world.GetTeamScore(2)} attackers");
    }

    [Test]
    public static void TwoPlayersHoldThePlaceOverTheNetwork()
    {
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = Mode, Bots = 0, Rules = new Dictionary<string, double> { ["waves_pause"] = 5, ["waves_enemies"] = 1, ["waves_return"] = 2, ["max_health"] = 1000 } });
        IScriptWorld world = match.Server;
        TestPlayer a = match.Join("A");
        match.RunUntil(() => world.Phase == "wave", 12, "the first wave");
        Check.That(world.GetTeamScore(2) == 1, $"one bot for one player: {world.GetTeamScore(2)}");
        TestPlayer b = match.Join("B", waits: true);
        match.RunUntil(() => a.Client.Alive && b.Client.Alive && b.Client.Team == 1, 8, "the second player joins in the wave");
        Check.That(b.Client.Markers.Any(marker => marker.Label.EndsWith("waves.post", StringComparison.Ordinal) && marker.Radius > 0), "sees the place to hold");
        // The script does the rest of the wave, here only the way over the network counts.
        for (int i = 0; world.Phase == "wave" && i < 40; i++)
        {
            foreach (IScriptPlayer enemy in world.Players.Where(player => player.Team == 2 && player.Alive).ToArray())
            {
                enemy.Hurt(5000, null);
            }

            match.Run(0.5);
        }

        match.RunUntil(() => world.Phase == "wave", 8, "the second wave");
        Check.That(world.GetTeamScore(2) == 2, $"one bot for each player: {world.GetTeamScore(2)}");
        world.Players.First(player => player.Name == "B").Hurt(5000, null);
        match.RunUntil(() => !b.Client.Alive, 2, "the fallen player");
        match.RunUntil(() => b.Client.Alive && world.Phase == "wave", 5, "the way back");
    }

    /// <summary>Bots on both sides. Prints what happened, which is also what the defaults were chosen by.</summary>
    [Test]
    public static void BotsPlayWavesOnEveryMap()
    {
        string[] maps = [.. TestMatch.BaseContent.Maps.Keys.Where(id => id is not ("base:testhall" or "base:range"))];
        var problems = new System.Collections.Concurrent.ConcurrentBag<string>();
        System.Threading.Tasks.Parallel.ForEach(maps, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 3 }, map =>
        {
            (int waves, string text) = Play(map, problems.Add);
            Console.WriteLine($"        {map}: {text}");
            if (waves == 0)
            {
                problems.Add($"{map}: {text}");
            }
        });

        Check.That(problems.IsEmpty, string.Join("\n", problems.Take(8)));
    }

    private static readonly double Minutes = double.TryParse(Environment.GetEnvironmentVariable("WAVES_MINUTES"), out double minutes) ? minutes : 5;
    private static readonly int Helpers = int.TryParse(Environment.GetEnvironmentVariable("WAVES_HELPERS"), out int helpers) ? helpers : 3;

    private static (int Waves, string Text) Play(string map, Action<string> problem)
    {
        var log = new List<string>();
        using GameServer server = BotTests.Start(new GameSettings { ModeId = Mode, MapId = map, Rules = new Dictionary<string, double> { ["waves_helpers"] = Helpers, ["waves_pause"] = 5, ["waves_tries"] = 20, ["end_time"] = 2 } }, log);
        IScriptWorld world = server;
        var lengths = new List<string>();
        double began = 0, longest = 0;
        int beaten = 0;
        string phase = "";
        // Three attempts can fail in a row on a large map. Where no wave is beaten, they get more time instead.
        double end = Minutes * 60;
        for (double time = 0; time < end; time += 0.25)
        {
            BotTests.Run(server, 0.25);
            if (world.Phase == "wave" && phase != "wave")
            {
                began = time;
            }
            else if (world.Phase != "wave" && phase == "wave")
            {
                bool won = world.Phase == "break" || (world.Phase == "result" && world.GetTeamScore(1) > 0);
                beaten += won ? 1 : 0;
                lengths.Add($"{(won ? "+" : "-")}{time - began:F0}");
                longest = Math.Max(longest, time - began);
            }

            phase = world.Phase;
            if (time + 0.25 >= end && beaten == 0 && end < Minutes * 180)
            {
                end += Minutes * 60;
            }
        }

        if (phase == "wave")
        {
            longest = Math.Max(longest, end - began);
            lengths.Add($"still running since {end - began:F0} with {world.GetTeamScore(1)} against {world.GetTeamScore(2)}");
        }

        if (Environment.GetEnvironmentVariable("WAVES_DEBUG") == map)
        {
            Console.WriteLine(string.Join("\n", world.Players.Select(player => $"{player.Name} team {player.Team} alive {player.Alive} {player.Position} {player.Health}")) + "\n" + string.Join("\n", server.Markers));
        }

        if (longest > 240)
        {
            problem($"{map}: a wave took {longest:F0} s");
        }

        log.Take(3).ToList().ForEach(line => problem($"{map}: {line}"));
        return (beaten, $"{beaten} beaten, seconds: {string.Join(" ", lengths)}");
    }

    private static FakeWorld Start(int players, Dictionary<string, double>? settings = null)
    {
        var world = new FakeWorld(Mode, settings ?? []);
        for (int i = 0; i < 12; i++)
        {
            world.JoinBot($"Bot {i}");
        }

        world.Run(2);
        Check.That(world.Phase == "waiting" && Bots(world).Length == 12, "bots alone do not begin");
        for (int i = 0; i < players; i++)
        {
            world.Join($"P{i}", 1);
        }

        world.RunUntilPhase("break", 2);
        Check.That(Humans(world).All(player => player.Alive), "all are there");
        return world;
    }

    private static FakeWorld.FakePlayer[] Humans(FakeWorld world) => [.. world.Players.Cast<FakeWorld.FakePlayer>().Where(player => !player.IsBot)];

    private static FakeWorld.FakePlayer[] Bots(FakeWorld world) => [.. world.Players.Cast<FakeWorld.FakePlayer>().Where(player => player.IsBot && player.Team == 2)];

    /// <summary>Shoots every attacker as soon as it is there.</summary>
    private static void Beat(FakeWorld world, Action<FakeWorld.FakePlayer>? seen = null)
    {
        FakeWorld.FakePlayer shooter = Humans(world).First(player => player.Alive);
        for (int i = 0; world.Phase == "wave"; i++)
        {
            Check.That(i < 2000, $"the wave does not end, {world.GetTeamScore(2)} left. {string.Join("; ", world.Errors)}");
            world.Run(0.25);
            foreach (FakeWorld.FakePlayer bot in Bots(world).Where(bot => bot.Alive))
            {
                seen?.Invoke(bot);
                world.Kill(bot, shooter);
            }
        }
    }

    private static void Done(FakeWorld world) => Check.That(world.Errors.Count == 0, string.Join("; ", world.Errors));
}
