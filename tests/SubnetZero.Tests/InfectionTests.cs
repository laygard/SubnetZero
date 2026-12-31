using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Infection: who turns when, who wins, and matches of bots on every map.</summary>
internal static class InfectionTests
{
    private const string Mode = "base:infection";
    private const string Claws = "base:zombie_claws";
    private const string Figure = "base:zombie";

    [Test]
    public static void ItNeedsTwoAndNobodyIsHurtBeforeTheOutbreak()
    {
        var world = new FakeWorld(Mode);
        FakeWorld.FakePlayer a = world.Join("A", 1);
        world.Run(3);
        Check.That(world.Phase == "waiting" && a.Alive, $"alone: {world.Phase}");
        FakeWorld.FakePlayer b = world.Join("B", 1);
        b.Respawn();
        Check.That(world.Phase == "outbreak" && a.Alive && b.Alive, $"two are enough: {world.Phase}");
        Check.That(world.Hit(a, b, "base:rifle_allround", 30) == 0, "too early");
        world.RunUntilPhase("live", 16);
        Check.That(world.Players.Count(IsZombie) == 1, "one of them");
        Done(world);
    }

    [Test]
    public static void TheNumberOfFirstZombiesGrowsWithTheGroup()
    {
        foreach ((int players, int expected) in new[] { (2, 1), (3, 1), (6, 1), (8, 1), (9, 2), (12, 2), (18, 3), (32, 5) })
        {
            FakeWorld world = Live(players);
            Check.That(world.Players.Count(IsZombie) == expected, $"{players} players: {world.Players.Count(IsZombie)}");
            Check.That(world.GetTeamScore(1) == players - expected && world.GetTeamScore(2) == expected, "the display counts both");
            Done(world);
        }

        FakeWorld many = Live(3, new() { ["infection_per_zombie"] = 2 });
        Check.That(many.Players.Count(IsZombie) == 2, "but somebody is left");
        Check.That(many.Players.Where(IsZombie).All(zombie => zombie.Health == 150), "not stronger than usual against so few");
        Done(many);
    }

    [Test]
    public static void WhoeverIsHitTurnsAndRisesOnTheSpot()
    {
        FakeWorld world = Live(6);
        FakeWorld.FakePlayer zombie = All(world).First(IsZombie), victim = All(world).First(player => !IsZombie(player)), other = All(world).Last(player => !IsZombie(player));
        Check.That(zombie.Loadout is [Claws] && zombie.Figure == Figure && zombie.Health == 250, "the first one looks like it and is strong");
        Check.That(victim.Loadout is null && victim.Figure is null, "survivors keep their choice");
        Check.That(world.Hit(victim, zombie, Claws, 60) == 100, "one hit is enough");
        Check.That(world.Hit(zombie, victim, "base:rifle_allround", 30) == 30, "bullets work as always");
        victim.Position = new Vector3(7, 0, 9);
        world.Kill(victim, zombie, Claws);
        Check.That(!IsZombie(victim) && world.GetTeamScore(1) == 4 && world.GetTeamScore(2) == 2, "counts at once, but the body stays the one of a survivor");
        world.Run(1);
        Check.That(IsZombie(victim), "turned while dead");
        victim.Position = Vector3.Zero;
        victim.Respawn();
        Check.That(victim.Position == new Vector3(7, 0, 9) && victim.Health == 150 && victim.Figure == Figure, $"rises where it happened: {victim.Position}, {victim.Health}");
        world.Kill(victim, other);
        victim.Position = Vector3.One;
        victim.Respawn();
        Check.That(IsZombie(victim) && victim.Position == Vector3.One, "a dead zombie stays one and starts anywhere");
        world.Kill(other, null, null);
        world.Run(1);
        other.Position = Vector3.One;
        other.Respawn();
        Check.That(IsZombie(other) && other.Position == Vector3.One, "a fall infects as well, but far from the place");
        Done(world);

        world = Live(4, new() { ["infection_hits"] = 3 });
        Check.That(world.Hit(All(world).First(player => !IsZombie(player)), All(world).First(IsZombie), Claws, 60) == 34, "three hits");
        Done(world);
    }

    [Test]
    public static void TheLastSurvivorWinsTheRoundAndTheMostRoundsWinTheMatch()
    {
        FakeWorld world = Live(4, new() { ["rounds"] = 2 });
        FakeWorld.FakePlayer hero = Survivors(world)[0];
        for (int round = 1; round <= 2; round++)
        {
            // Everybody has a turn as the first zombie, so the hero may be one in the second round.
            FakeWorld.FakePlayer best = Survivors(world).Contains(hero) ? hero : Survivors(world)[0];
            Infect(world, Survivors(world).Where(player => player != best));
            Check.That(world.Banners.Last() == $"infection.last|{best.Name}" && world.Markers.ContainsKey("base:last"), world.Banners.Last());
            Check.That(best.HudLines["base:wins"] == $"infection.wins|{(best == hero ? round : 1)}", best.HudLines["base:wins"]);
            Check.That(world.Phase == "live", "the zombies still want the last one");
            Infect(world, [best]);
            Check.That(world.Phase == "round_end" && world.Banners.Last() == $"infection.all_infected|{best.Name}", world.Banners.Last());
            if (round == 1)
            {
                world.RunUntilPhase("outbreak", 8);
                Check.That(All(world).All(player => player.Alive && player.Team == 1 && player.Loadout is null && player.Figure is null) && world.Markers.Count == 0, "all are healthy again");
                world.RunUntilPhase("live", 16);
            }
            else
            {
                hero.Kills += best == hero ? 0 : 5;
            }
        }

        world.RunUntilPhase("result", 8);
        Check.That(world.Winner == hero.Id, $"{world.Winner} instead of {hero.Id}");
        world.RunUntilPhase("outbreak", 15);
        Check.That(hero.HudLines["base:wins"] == "infection.wins|0", "the next match begins from zero");
        Done(world);
    }

    [Test]
    public static void WhoeverLivesUntilTheEndHasWonOnce()
    {
        FakeWorld world = Live(5, new() { ["infection_time"] = 60, ["rounds"] = 1 });
        FakeWorld.FakePlayer[] left = Survivors(world)[..2];
        Infect(world, Survivors(world).Except(left));
        world.RunUntilPhase("round_end", 61);
        Check.That(world.Banners.Last() == "infection.survived|2" && left.All(player => player.HudLines["base:wins"] == "infection.wins|1"), world.Banners.Last());
        left[0].Kills = left[1].Kills = 2;
        world.RunUntilPhase("result", 8);
        Check.That(world.Winner == 0, "both are equally good");
        Done(world);

        world = Live(4, new() { ["infection_time"] = 60 });
        FakeWorld.FakePlayer last = Survivors(world)[0];
        Infect(world, Survivors(world).Where(player => player != last));
        world.RunUntilPhase("round_end", 61);
        Check.That(world.Banners.Last() == $"infection.survived_one|{last.Name}" && last.HudLines["base:wins"] == "infection.wins|1", "not counted twice");
        Done(world);
    }

    [Test]
    public static void EverybodyHasATurnAsTheFirst()
    {
        FakeWorld world = Live(4, new() { ["rounds"] = 4, ["infection_time"] = 30 });
        var first = new HashSet<ushort>();
        for (int round = 1; round <= 4; round++)
        {
            first.Add(All(world).Single(IsZombie).Id);
            world.RunUntilPhase("round_end", 31);
            if (round < 4)
            {
                world.RunUntilPhase("live", 30);
            }
        }

        Check.That(first.Count == 4, $"only {first.Count} different ones");
        Done(world);
    }

    [Test]
    public static void ComingAndGoingNeverStopsTheRound()
    {
        FakeWorld world = Live(4);
        FakeWorld.FakePlayer late = world.Join("Late", 1);
        late.Respawn();
        Check.That(IsZombie(late) && late.Health == 150 && world.Phase == "live", "joins as a zombie");
        foreach (FakeWorld.FakePlayer zombie in All(world).Where(IsZombie).ToList())
        {
            world.Leave(zombie);
        }

        world.Run(1);
        Check.That(world.Phase == "live" && All(world).Count(IsZombie) == 1 && All(world).Count() == 3, "somebody takes the place of the last zombie");
        FakeWorld.FakePlayer[] left = Survivors(world);
        world.Leave(left[0]);
        Check.That(world.Banners.Last() == $"infection.last|{left[1].Name}", world.Banners.Last());
        world.Leave(left[1]);
        Check.That(world.Phase == "round_end" && world.Markers.Count == 0, $"nobody is left: {world.Phase}");
        world.RunUntilPhase("waiting", 8);
        Check.That(All(world).Single() is { Alive: true, Team: 1, Loadout: null }, "alone again");
        Done(world);
    }

    [Test]
    public static void NobodyChoosesTheTeamOrTheClaws()
    {
        ModContent content = TestMatch.BaseContent;
        GameModeInfo mode = content.Modes[Mode];
        Check.That(mode is { HasTeams: true, ChoosesTeams: false, PlayerWins: true, TeamNames.Count: 2 }, "the script decides");
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = Mode, Bots = 5, Rules = new Dictionary<string, double> { ["infection_prepare"] = 3 } });
        TestPlayer a = match.Join("A");
        IScriptWorld world = match.Server;
        a.Client.WantedTeam = 2;
        match.RunUntil(() => a.Client.Alive, 5, "the start");
        match.Run(1);
        Check.That(world.Phase == "outbreak" && world.Players.All(player => player.Team == 1), $"{world.Phase}: everybody is a survivor, the wish does not count");
        match.RunUntil(() => world.Phase == "live", 8, "the outbreak");
        match.Run(0.5);
        IScriptPlayer first = world.Players.First(player => player.Team == 2);
        int figure = content.Characters.ToList().FindIndex(character => character.Id == Figure);
        Check.That(first.Weapon == Claws && first.Health == 250, $"{first.Weapon}, {first.Health}");
        Check.That(a.Client.Roster.First(entry => entry.Team == 2) is { } zombie && a.Client.GetCosmetics(zombie.PlayerId).Character == figure, "looks like a zombie");
        Check.That(a.Client.Roster.Where(entry => entry.Team == 1).All(entry => a.Client.GetCosmetics(entry.PlayerId).Character != figure), "and nobody else does");
        first.Refill();
        match.Run(0.2);
        Check.That(first.Weapon == Claws, "no grenades for zombies");
    }

    /// <summary>A few rounds of bots. Prints what happened, which is also what the defaults were chosen by.</summary>
    [Test]
    public static void BotsPlayRoundsOnEveryMap()
    {
        string[] maps = [.. TestMatch.BaseContent.Maps.Keys.Where(id => id is not ("base:testhall" or "base:range"))];
        var problems = new System.Collections.Concurrent.ConcurrentBag<string>();
        System.Threading.Tasks.Parallel.ForEach(maps, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 3 }, map =>
        {
            foreach (int bots in Sizes)
            {
                (int infected, int byZombies, int rounds, string text) = PlayRounds(map, bots, problems.Add);
                Console.WriteLine($"        {map} with {bots}: {text}");
                if (rounds < Rounds || IsTooFew(infected, byZombies))
                {
                    problems.Add($"{map} with {bots}: {text}");
                }
            }
        });

        Check.That(problems.IsEmpty, string.Join("\n", problems.Take(8)));
    }

    private static readonly int Rounds = int.TryParse(Environment.GetEnvironmentVariable("INFECTION_ROUNDS"), out int rounds) ? rounds : 1;
    private static readonly int[] Sizes = Environment.GetEnvironmentVariable("INFECTION_SIZES") is { Length: > 0 } sizes ? [.. sizes.Split(',').Select(int.Parse)] : [8];

    private static bool IsTooFew(int infected, int byZombies) => infected == 0 || byZombies * 2 < infected;

    private static (int Infected, int ByZombies, int Rounds, string Text) PlayRounds(string map, int bots, Action<string> problem)
    {
        var log = new List<string>();
        using GameServer server = BotTests.Start(new GameSettings { ModeId = Mode, MapId = map, Bots = bots, Rules = new Dictionary<string, double> { ["rounds"] = 100, ["infection_prepare"] = 8, ["end_time"] = 1 } }, log);
        IScriptWorld world = server;
        int infected = 0, kills = 0, falls = 0, rounds = 0, survived = 0;
        (int Survivors, int Kills, int Deaths, double Time) began = default;
        var lengths = new List<double>();
        string phase = "";
        // In a single round the survivors can be lucky. Where they were, two more are played, and all of them count.
        int wanted = Rounds;
        for (double time = 0; time < (wanted * 200) + 30 && rounds < wanted; time += 0.25)
        {
            BotTests.Run(server, 0.25);
            int Total(Func<IScriptPlayer, int> value) => world.Players.Sum(value);
            if (world.Phase == "live" && phase != "live")
            {
                began = (world.Players.Count(player => player.Team == 1), Total(player => player.Kills), Total(player => player.Deaths), time);
            }
            else if (world.Phase != "live" && phase == "live")
            {
                rounds++;
                lengths.Add(time - began.Time);
                int left = world.GetTeamScore(1), scored = Total(player => player.Kills) - began.Kills;
                survived += left;
                infected += began.Survivors - left;
                kills += scored;
                falls += Total(player => player.Deaths) - began.Deaths - scored;
                if (rounds == Rounds && IsTooFew(infected, infected - falls))
                {
                    wanted += 2;
                }
            }

            phase = world.Phase;
        }

        log.Take(3).ToList().ForEach(line => problem($"{map}: {line}"));
        return (infected, infected - falls, rounds, $"{rounds} rounds of {string.Join("/", lengths.Select(length => $"{length:F0}"))} s, {infected} infected, {survived} survived, {kills} kills, {falls} accidents");
    }

    private static FakeWorld Live(int players, Dictionary<string, double>? settings = null)
    {
        var world = new FakeWorld(Mode, settings ?? []);
        for (int i = 0; i < players; i++)
        {
            world.Join($"P{i}", 1).Respawn();
        }

        world.RunUntilPhase("live", 30);
        return world;
    }

    private static IEnumerable<FakeWorld.FakePlayer> All(FakeWorld world) => world.Players.Cast<FakeWorld.FakePlayer>();

    private static FakeWorld.FakePlayer[] Survivors(FakeWorld world) => [.. All(world).Where(player => !IsZombie(player) && player.Alive)];

    private static bool IsZombie(IScriptPlayer player) => player.Team == 2;

    private static void Infect(FakeWorld world, IEnumerable<FakeWorld.FakePlayer> victims)
    {
        foreach (FakeWorld.FakePlayer victim in victims.ToList())
        {
            world.Kill(victim, All(world).First(player => IsZombie(player) && player.Alive), Claws);
            world.Run(0.6);
            victim.Respawn();
        }
    }

    private static void Done(FakeWorld world) => Check.That(world.Errors.Count == 0, string.Join("; ", world.Errors));
}
