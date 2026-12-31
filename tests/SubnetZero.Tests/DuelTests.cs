using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>One against one with a tree: any number of players, coming and going, the ring, and whole tournaments of bots on every map.</summary>
internal static class DuelTests
{
    private const string Mode = "base:duel";

    [Test]
    public static void EveryNumberOfPlayersFindsOneWinner()
    {
        foreach (int players in new[] { 2, 3, 4, 5, 6, 7, 8, 9, 15, 16, 17, 31, 32 })
        {
            FakeWorld world = Start(players, 0);
            world.RunUntilPhase("duel_tree", 60);
            BracketDescription drawn = world.Bracket!;
            int size = (int)BitOperations.RoundUpToPowerOf2((uint)players);
            Check.That(drawn.Open && drawn.Players.Count == players && drawn.Duels.Count == size - 1, $"{players}: {drawn.Players.Count} in {drawn.Duels.Count} duels");
            Check.That(drawn.Duels.Count(duel => duel.Bye) == size - players && drawn.Duels.All(duel => !duel.Bye || duel.Round == 1), $"{players}: byes");
            Check.That(drawn.Players.Select(player => player.Name).Distinct().Count() == players, $"{players}: everybody once");
            var losses = new Dictionary<string, int>();
            int duels = 0;
            while (world.Phase != "duel_champion")
            {
                world.RunUntilPhase("duel_ready", 30);
                FakeWorld.FakePlayer[] both = Alive(world);
                Check.That(both.Length == 2 && both.All(player => player.Frozen) && !world.Bracket!.Open, $"{players}: {both.Length} of them fight");
                Check.That(both[0].Loadout!.SequenceEqual(both[1].Loadout!) && both[0].Loadout!.Count(id => id.StartsWith("base:grenade", StringComparison.Ordinal)) == 3, string.Join(" ", both[0].Loadout!));
                Vector3 middle = world.Markers.Single(marker => marker.Key.EndsWith("ring", StringComparison.Ordinal)).Value.Position;
                Check.That(both.All(player => Vector3.Dot(Vector3.Normalize(new Vector3(middle.X - player.Position.X, 0, middle.Z - player.Position.Z)), PlayerState.DirectionFromAngles(player.Yaw, 0)) > 0.99f), "both look at the middle of the ring");
                WinDuel(world, both[0]);
                losses[both[1].Name] = losses.GetValueOrDefault(both[1].Name) + 1;
                duels++;
                while (world.Phase == "duel_over")
                {
                    world.Run(0.5);
                }
            }

            IReadOnlyDictionary<ushort, int> places = world.Bracket!.Places();
            int rounds = world.Bracket.Duels.Max(duel => duel.Round);
            BracketDuel final = world.Bracket.Duels.Single(duel => duel.Round == rounds);
            Check.That(places.Count == players && places.Values.Count(place => place == 1) == 1 && places.Values.Count(place => place == 2) == 1, $"{players}: one first and one second: {string.Join(" ", places.Values.Order())}");
            Check.That(places[world.Bracket.Players[(final.Winner == 1 ? final.First : final.Second) - 1].Id] == 1, $"{players}: the winner is on top");
            Check.That(players < 4 || places.Values.Count(place => place == 3) == 2, $"{players}: two share the third place");
            Check.That(duels == players - 1 && losses.Count == players - 1 && losses.Values.All(count => count == 1), $"{players}: {duels} duels, {losses.Count} are out");
            world.RunUntilPhase("result", 10);
            Check.That(world.Players.First(player => player.Id == world.Winner).Name is string best && !losses.ContainsKey(best), $"{players}: the winner has never lost");
            world.RunUntilPhase("duel_tree", 30);
            Check.That(world.Bracket!.Players.Count == players, "all of them are in the next one");
            Done(world);
        }
    }

    [Test]
    public static void PlayersMeetBotsFirstAndBotsAloneAreDrawn()
    {
        for (int run = 0; run < 10; run++)
        {
            FakeWorld world = Start(3, 4);
            world.RunUntilPhase("duel_tree", 60);
            string[] humans = [.. world.Players.Where(player => !player.IsBot).Select(player => player.Name)];
            BracketDuel[] first = [.. world.Bracket!.Duels.Where(duel => duel.Round == 1)];
            Check.That(first.Count(duel => duel.Bye) == 1 && !humans.Contains(NameOf(world, first.Single(duel => duel.Bye).First)), "a bot goes on without an opponent");
            Check.That(first.Where(duel => !duel.Bye).All(duel => humans.Contains(NameOf(world, duel.First)) != humans.Contains(NameOf(world, duel.Second))), "everybody begins against a bot");
            int fought = 0;
            while (world.Phase != "duel_champion")
            {
                world.RunUntilPhase("duel_ready", 30);
                FakeWorld.FakePlayer[] both = Alive(world);
                Check.That(both.Any(player => !player.IsBot), "nobody has to watch two bots");
                WinDuel(world, both.First(player => player.IsBot || !both.Any(other => other.IsBot)));
                fought++;
                while (world.Phase == "duel_over")
                {
                    world.Run(0.5);
                }
            }

            Check.That(fought == 3, $"all three have lost in {fought} duels, the rest was drawn");
            Check.That(world.Bracket!.Duels.All(duel => duel.Winner != 0), "the tree is complete");
            Done(world);
        }

        FakeWorld watched = Start(1, 3, new() { ["duel_bots"] = 0 });
        for (int i = 0; i < 3; i++)
        {
            watched.RunUntilPhase("duel_ready", 60);
            WinDuel(watched, Alive(watched)[0]);
            watched.Run(8);
        }

        watched.RunUntilPhase("duel_champion", 10);
        Done(watched);
    }

    [Test]
    public static void MoreRoundsCountInTheFinal()
    {
        FakeWorld world = Start(3, 0, new() { ["duel_wins"] = 1, ["duel_final_wins"] = 2 });
        world.RunUntilPhase("duel", 60);
        Kill(world, 1);
        Check.That(world.Phase == "duel_over" && world.Banners.Last().StartsWith("duel.wins|", StringComparison.Ordinal), world.Banners.Last());
        world.RunUntilPhase("duel", 60);
        string first = Live(world).Item1.Name;
        for (int i = 0; i < 3; i++)
        {
            Check.That(world.Phase == "duel", world.Phase);
            Kill(world, i == 0 ? 0 : 1);
            if (i < 2)
            {
                Check.That(world.Phase == "duel_pause", $"{i}: {world.Phase}");
                world.RunUntilPhase("duel", 60);
            }
        }

        BracketDuel final = world.Bracket!.Duels[^1];
        Check.That(final is { FirstWins: 2, SecondWins: 1, Winner: 1 } && world.Banners.Last().StartsWith($"duel.wins_final|{first}|", StringComparison.Ordinal), $"{final}, {world.Banners.Last()}");
        Done(world);
    }

    [Test]
    public static void HealthDecidesWhenTheTimeIsOver()
    {
        FakeWorld world = Start(2, 0, new() { ["duel_final_wins"] = 1, ["duel_time"] = 30, ["duel_radius"] = 60 });
        world.RunUntilPhase("duel", 60);
        (FakeWorld.FakePlayer a, FakeWorld.FakePlayer b) = Live(world);
        Vector3 middle = world.Markers["base:ring"].Position;
        (a.Health, b.Health) = (40, 70);
        a.Position = b.Position = middle;
        world.RunUntilPhase("duel_over", 31);
        Check.That(world.Bracket!.Duels[0].Winner == 2 && Math.Abs(world.Markers["base:ring"].Radius - 4) < 0.1f, $"radius {world.Markers["base:ring"].Radius}");
        Done(world);

        world = Start(2, 0, new() { ["duel_final_wins"] = 1, ["duel_time"] = 30 });
        for (int i = 0; i < 3; i++)
        {
            world.RunUntilPhase("duel", 60);
            (a, b) = Live(world);
            a.Health = b.Health = 100;
            a.Position = b.Position = world.Markers["base:ring"].Position;
            world.RunUntilPhase(i < 2 ? "duel_pause" : "duel_over", 31);
        }

        Check.That(world.Bracket!.Duels[0].Winner != 0, "luck decides after two rounds without a winner");
        Done(world);
    }

    [Test]
    public static void TheRingHurtsOutsideAndOpponentsAreMarked()
    {
        FakeWorld world = Start(2, 0, new() { ["duel_outside"] = 10 });
        world.RunUntilPhase("duel", 60);
        (FakeWorld.FakePlayer a, FakeWorld.FakePlayer b) = Live(world);
        MarkerDescription ring = world.Markers["base:ring"];
        Check.That(Horizontal(a.Position, ring.Position) < ring.Radius && Horizontal(b.Position, ring.Position) < ring.Radius && Vector3.Distance(a.Position, b.Position) > 8, $"{a.Position} and {b.Position} around {ring.Position}");
        a.Health = b.Health = 100;
        a.Position = ring.Position;
        b.Position = ring.Position + new Vector3(ring.Radius + 3, 0, 0);
        world.Run(3.1);
        Check.That(a.Health == 100 && b.Health == 70 && b.Texts.Contains("duel.outside") && !a.Texts.Contains("duel.outside"), $"{a.Health}, {b.Health}");
        b.Position = ring.Position;
        Check.That(!world.Markers.ContainsKey("base:first"), "nobody is marked yet");
        world.Run(18);
        Check.That(world.Markers["base:first"].Player == a.Id && world.Markers["base:second"].Player == b.Id, "both are marked");
        Check.That(world.Hit(a, b, "base:rifle_allround", 30) == 30, "they can hit each other");
        world.Kill(a, b);
        Check.That(!world.Markers.ContainsKey("base:first") && world.Hit(b, a, "base:grenade_frag", 30) == 0, "after the round nothing counts any more");
        Done(world);
    }

    [Test]
    public static void ComingAndGoingNeverStopsTheTournament()
    {
        // In a duel the other one goes on.
        FakeWorld world = Start(4, 0);
        world.RunUntilPhase("duel", 60);
        (FakeWorld.FakePlayer a, FakeWorld.FakePlayer b) = Live(world);
        world.Leave(a);
        Check.That(world.Phase == "duel_over" && world.Banners.Last() == $"duel.gave_up|{b.Name}|{a.Name}", world.Banners.Last());
        FakeWorld.FakePlayer again = world.Join(a.Name, 0, returned: true);
        Check.That(again.HudLines["base:duel"] == "duel.next_time", "leaving is no second chance");

        // Whoever waits for a duel can be replaced.
        FakeWorld.FakePlayer waiting = Humans(world).First(player => player != b && player != again);
        world.Leave(waiting);
        FakeWorld.FakePlayer late = world.Join("Late", 0);
        Check.That(late.HudLines["base:duel"] == "duel.wait" && world.Bracket!.Players.Any(player => player.Id == late.Id && player.Name == "Late"), late.HudLines["base:duel"]);
        world.RunUntilPhase("duel", 60);
        Check.That(Alive(world).Contains(late), "fights in the same place of the tree");

        // Between two duels nobody is there for the next one.
        WinDuel(world, late);
        world.RunUntilPhase("duel_tree", 10);
        world.Leave(late);
        world.Run(0.1);
        Check.That(world.Phase == "duel_champion" && NameOf(world, world.Bracket!.Duels[^1].First) == b.Name, $"{world.Phase}: {b.Name} wins without a final");
        world.RunUntilPhase("result", 10);
        Check.That(world.Winner == b.Id, $"{world.Winner}");
        Done(world);

        // A late player against somebody who had no opponent.
        world = Start(3, 0);
        world.RunUntilPhase("duel", 60);
        late = world.Join("Late", 0);
        Check.That(!world.Bracket!.Duels.Any(duel => duel.Bye) && late.HudLines["base:duel"] == "duel.wait" && !late.Alive, "takes the free place");
        for (int i = 0; i < 3; i++)
        {
            WinDuel(world, Alive(world)[0]);
            world.Run(8);
            if (i < 2)
            {
                world.RunUntilPhase("duel", 20);
            }
        }

        world.RunUntilPhase("duel_champion", 10);
        Done(world);

        // Everybody leaves, then others come.
        world = Start(2, 0);
        world.RunUntilPhase("duel", 60);
        foreach (FakeWorld.FakePlayer player in Humans(world))
        {
            world.Leave(player);
        }

        world.RunUntilPhase("waiting", 30);
        FakeWorld.FakePlayer alone = world.Join("Alone", 0);
        world.Run(20);
        Check.That(world.Phase == "waiting" && alone.Alive && world.Bracket is null, "walks around until somebody comes");
        world.Join("Second", 0);
        world.RunUntilPhase("duel", 60);
        Done(world);
    }

    [Test]
    public static void RandomComingAndGoing()
    {
        for (int seed = 0; seed < 25; seed++)
        {
            var random = new Random(seed);
            FakeWorld world = Start(2 + random.Next(6), random.Next(6), new() { ["duel_bots"] = seed % 2, ["duel_time"] = 15 });
            int results = 0;
            string phase = "";
            for (int i = 0; i < 2500; i++)
            {
                world.Run(0.25);
                FakeWorld.FakePlayer[] all = [.. world.Players.Cast<FakeWorld.FakePlayer>()];
                switch (random.Next(60))
                {
                    case 0 when all.Length > 0:
                        world.Leave(all[random.Next(all.Length)]);
                        break;
                    case 1 when all.Length < 14:
                        world.Join($"P{i}", 0);
                        break;
                    case 2 when all.Length < 14:
                        world.JoinBot($"Bot {i}");
                        break;
                    case < 10 when world.Phase == "duel":
                        Kill(world, random.Next(2));
                        break;
                }

                Check.That(world.Errors.Count == 0, $"seed {seed}: {string.Join("; ", world.Errors)}");
                Check.That(world.Phase is not "duel" || Alive(world).Length == 2, $"seed {seed}: {Alive(world).Length} fight");
                results += world.Phase == "result" && phase != "result" ? 1 : 0;
                phase = world.Phase;
            }

            Check.That(results > 0, $"seed {seed}: no tournament has ended");
        }
    }

    [Test]
    public static void TheTreeFitsIntoOneMessage()
    {
        foreach (int number in new[] { 2, 32, BracketDescription.MostPlayers })
        {
            BracketPlayer[] players = [.. Enumerable.Range(1, number).Select(i => new BracketPlayer((ushort)i, $"Müller 😀 {i} aus Hannover"))];
            var duels = new List<BracketDuel>();
            for ((int round, int count) = (1, number / 2); count > 0; round++, count /= 2)
            {
                duels.AddRange(Enumerable.Range(0, count).Select(i => new BracketDuel((byte)round, (byte)((i * 2) + 1), (byte)((i * 2) + 2), 15, 3, (byte)(i % 3), i % 5 == 0, i == 1)));
            }

            PacketWriter written = ModMessageFormat.Write(new PacketWriter(), new BracketMessage(new BracketDescription(players, duels, true)));
            Check.That(written.Length <= ReliableStream.MaxMessageSize, $"{number}: {written.Length} bytes");
            BracketDescription read = ((BracketMessage)ModMessageFormat.Read(written.Data.ToArray())!).Bracket;
            Check.That(read.Open && read.Duels.SequenceEqual(duels) && read.Players.Select(player => player.Id).SequenceEqual(players.Select(player => player.Id)), $"{number}: arrives as it was");
            Check.That(number > 2 || read.Players[0].Name.StartsWith("Müller 😀 1", StringComparison.Ordinal), read.Players[0].Name);
        }
    }

    [Test]
    public static void TheOthersWatchOverTheNetwork()
    {
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = Mode, Bots = 0, Rules = new Dictionary<string, double> { ["duel_signup"] = 3, ["duel_pause"] = 3, ["duel_ready"] = 2, ["duel_wins"] = 1 } });
        IScriptWorld world = match.Server;
        TestPlayer[] players = [match.Join("A"), match.Join("B"), match.Join("C")];
        match.RunUntil(() => players.All(player => player.Client.Bracket is { Open: true, Players.Count: 3, Duels.Count: 3 }), 12, "the tree");
        match.RunUntil(() => world.Phase == "duel", 8, "the first duel");
        match.Run(0.3);
        TestPlayer watcher = players.Single(player => !player.Client.Alive);
        Check.That(watcher.Client.Bracket is { Open: false } && watcher.Client.Bracket.Duels.Count(duel => duel.Live) == 1, "the tree is closed while they fight");
        Check.That(SpectatorRules.Choices(watcher.Client.GetRemotePlayers(), 0).Count == 2, "both can be watched");
        Check.That(!SpectatorRules.MayFly(watcher.Client.GetRemotePlayers(), 0, respawn: false, secret: false), "but only through their eyes");
        IScriptPlayer[] both = [.. world.Players.Where(player => player.Alive)];
        Check.That(both[0].Weapon == both[1].Weapon && both.All(player => player.Weapon is not ("base:knife" or "")), $"{both[0].Weapon} against {both[1].Weapon}");
        TestPlayer late = match.Join("D", waits: true);
        match.RunUntil(() => late.Client.Bracket is { Players.Count: 4 }, 5, "somebody who comes later gets the tree and a place in it");
        both[0].Hurt(5000, both[1]);
        match.RunUntil(() => watcher.Client.Bracket!.Duels.Any(duel => duel is { Round: 1, Winner: not 0 }), 3, "the result");
    }

    /// <summary>Whole tournaments of bots. Prints how long the rounds took, which is also what the defaults were chosen by.</summary>
    [Test]
    public static void BotsPlayTournamentsOnEveryMap()
    {
        string[] maps = [.. TestMatch.BaseContent.Maps.Keys.Where(id => id is not "base:range")];
        var problems = new System.Collections.Concurrent.ConcurrentBag<string>();
        System.Threading.Tasks.Parallel.ForEach(maps, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 3 }, map =>
        {
            var log = new List<string>();
            using GameServer server = BotTests.Start(new GameSettings { ModeId = Mode, MapId = map, Bots = 5, Rules = new Dictionary<string, double> { ["duel_signup"] = 5, ["duel_pause"] = 3 } }, log);
            IScriptWorld world = server;
            var lengths = new List<double>();
            double began = 0;
            int byTime = 0, outside = 0;
            string phase = "";
            double time = 0;
            for (; time < 1500 && world.Phase != "result"; time += 0.25)
            {
                BotTests.Run(server, 0.25);
                if (world.Phase == "duel" && phase != "duel")
                {
                    began = time;
                    IScriptPlayer[] both = [.. world.Players.Where(player => player.Alive)];
                    MarkerMessage ring = server.Markers.Single(marker => marker.Radius > 0);
                    if (both.Length != 2 || both.Any(player => Horizontal(player.Position, ring.Position) > ring.Radius) || Vector3.Distance(both[0].Position, both[1].Position) < 8)
                    {
                        problems.Add($"{map}: starts at {string.Join(" and ", both.Select(player => player.Position))} around {ring.Position}");
                    }
                }
                else if (world.Phase != "duel" && phase == "duel")
                {
                    lengths.Add(time - began);
                    byTime += time - began >= 59.5 ? 1 : 0;
                }

                if (world.Phase == "duel" && server.Markers.FirstOrDefault(marker => marker.Radius > 0) is { } now)
                {
                    outside += world.Players.Count(player => player.Alive && Horizontal(player.Position, now.Position) > now.Radius);
                }

                phase = world.Phase;
            }

            Console.WriteLine($"        {map}: {time:F0} s, {lengths.Count} rounds of {lengths.DefaultIfEmpty().Average():F0} s, {byTime} until the end, {outside / 4.0:F1} s outside");
            if (world.Phase != "result" || lengths.Count < 9 || byTime * 3 > lengths.Count)
            {
                problems.Add($"{map}: {world.Phase} after {time:F0} s, {lengths.Count} rounds, {byTime} until the end");
            }

            log.Take(3).ToList().ForEach(line => problems.Add($"{map}: {line}"));
        });

        Check.That(problems.IsEmpty, string.Join("\n", problems.Take(8)));
    }

    private static float Horizontal(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));

    private static FakeWorld Start(int players, int bots, Dictionary<string, double>? settings = null)
    {
        var world = new FakeWorld(Mode, settings);
        for (int i = 0; i < players; i++)
        {
            world.Join($"P{i}", 0);
        }

        for (int i = 0; i < bots; i++)
        {
            world.JoinBot($"Bot {i}");
        }

        return world;
    }

    private static FakeWorld.FakePlayer[] Humans(FakeWorld world) => [.. world.Players.Cast<FakeWorld.FakePlayer>().Where(player => !player.IsBot)];

    private static FakeWorld.FakePlayer[] Alive(FakeWorld world) => [.. world.Players.Cast<FakeWorld.FakePlayer>().Where(player => player.Alive)];

    private static string NameOf(FakeWorld world, byte number) => world.Bracket!.Players[number - 1].Name;

    /// <summary>Both who fight, in the order of the tree.</summary>
    private static (FakeWorld.FakePlayer, FakeWorld.FakePlayer) Live(FakeWorld world)
    {
        BracketDuel live = world.Bracket!.Duels.Single(duel => duel.Live);
        FakeWorld.FakePlayer Of(byte number) => world.Players.Cast<FakeWorld.FakePlayer>().Single(player => player.Id == world.Bracket.Players[number - 1].Id);
        return (Of(live.First), Of(live.Second));
    }

    /// <param name="loser">0 for the first one of the duel, 1 for the second one.</param>
    private static void Kill(FakeWorld world, int loser)
    {
        (FakeWorld.FakePlayer a, FakeWorld.FakePlayer b) = Live(world);
        world.Kill(loser == 0 ? a : b, loser == 0 ? b : a);
    }

    private static void WinDuel(FakeWorld world, FakeWorld.FakePlayer winner)
    {
        while (world.Phase != "duel_over")
        {
            world.RunUntilPhase("duel", 30);
            world.Kill(Alive(world).Single(player => player != winner), winner);
        }
    }

    private static void Done(FakeWorld world) => Check.That(world.Errors.Count == 0, string.Join("; ", world.Errors));
}
