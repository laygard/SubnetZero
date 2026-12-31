using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Bots play alone on a server without network, much faster than in reality.</summary>
internal static class BotTests
{
    [Test]
    public static void WaysAreFoundOnEveryMap()
    {
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values)
        {
            long started = Stopwatch.GetTimestamp();
            var grid = new NavGrid(map);
            double build = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            Check.That(grid.Places.Count > 500, $"{map.Id}: {grid.Places.Count} places");
            var random = new Random(5);
            started = Stopwatch.GetTimestamp();
            for (int i = 0; i < 40; i++)
            {
                Vector3 from = map.Spawns[random.Next(map.Spawns.Count)].Position;
                Vector3 to = grid.Places[random.Next(grid.Places.Count)];
                List<Vector3>? path = grid.FindPath(from, to);
                Check.That(path is not null && Vector3.Distance(path[^1], to) < 0.1f, $"{map.Id}: no way from {from} to {to}");
            }

            double search = Stopwatch.GetElapsedTime(started).TotalMilliseconds / 40;
            Check.That(build < 3000 && search < 40, $"{map.Id}: {build:F0} ms to build, {search:F1} ms for each way");
        }
    }

    [Test]
    public static void SortedBoxesAnswerLikeTheMap()
    {
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values)
        {
            var boxes = new BoxFinder(map);
            var random = new Random(7);
            int free = 0;
            for (int i = 0; i < 2000; i++)
            {
                Vector3 place = map.Spawns[random.Next(map.Spawns.Count)].Position + new Vector3((random.NextSingle() * 60) - 30, (random.NextSingle() * 10) - 4, (random.NextSingle() * 60) - 30);
                var body = new Aabb(place, place + new Vector3(0.1f + (random.NextSingle() * 3), 0.1f + (random.NextSingle() * 2), 0.1f + (random.NextSingle() * 3)));
                bool wanted = map.IsFree(body);
                Check.That(boxes.IsFree(body) == wanted, $"{map.Id}: {body} should be {(wanted ? "free" : "taken")}");
                free += wanted ? 1 : 0;
            }

            Check.That(free is > 50 and < 1950, $"{map.Id}: {free} of 2000 were free, that proves nothing");
        }
    }

    [Test]
    public static void NobodyFallsThroughAFloor()
    {
        // A cellar in Borgo lies less than three meters below a parlour: barrels stand under its floor.
        GameMap map = TestMatch.BaseContent.Maps["base:borgo"];
        var grid = new NavGrid(map);
        List<Vector3> path = grid.FindPath(new Vector3(27, 4.8f, 6), new Vector3(27, 0, 10)) ?? throw new TestFailedException("no way into the cellar");
        float length = path.Zip(path.Skip(1), Vector3.Distance).Sum();
        Check.That(length > 12, $"the way from the parlour into the cellar is only {length:F1} m long");
    }

    [Test]
    public static void BotsWalkToAPointWithoutGettingStuck()
    {
        GameMap map = TestMatch.BaseContent.Maps["base:power_plant"];
        var grid = new NavGrid(map);
        MapZone site = map.Zones.Single(zone => zone.Name == "site_a");
        Vector3 target = grid.NearestPlace((site.Bounds.Min + site.Bounds.Max) / 2)!.Value;
        foreach (SpawnPoint spawn in map.Spawns.Where((_, i) => i % 5 == 0))
        {
            var brain = new BotBrain(grid, map, TestMatch.BaseContent.Weapons, BotSkill.Levels[1], 3) { Goal = new BotGoal(target, 1, false) };
            var state = new PlayerState { Position = spawn.Position, Yaw = spawn.Yaw, Modifiers = MovementModifiers.None };
            WeaponHandling.Equip(ref state, TestMatch.BaseContent.Weapons, 0, 0);
            float time = 0;
            for (uint i = 1; Vector3.Distance(state.Position, target) > 1.1f; i++)
            {
                time = i / 64f;
                Check.That(time < 40, $"from {spawn.Position}: stuck at {state.Position}");
                BotCommand command = brain.Think(new BotView(time, state, [], false));
                if (brain.WantsPath)
                {
                    brain.SearchPath(state, time);
                }

                PlayerMovement.Step(ref state, new PlayerInput(i, command.Buttons, command.Yaw, command.Pitch, 0, command.Slot), map, new MovementSettings(), 1 / 64f, 0.92f);
            }
        }
    }

    [Test]
    public static void BotsCrawlThroughLowWays()
    {
        GameMap map = TestMatch.BaseContent.Maps["base:uboot"];
        var grid = new NavGrid(map);
        Check.That(grid.HasCrawlways && grid.Places.All(place => !grid.IsLow(place)), "crawlways are no places to stand");
        // From the missile hall below the deck to the reactor, from the foreship to the pool, and from the officers' side to the reactor
        foreach ((Vector3 from, Vector3 to) in ((Vector3, Vector3)[])[(new(-9, 0, -1.5f), new(9.5f, 0, -7)), (new(-30.2f, 3.2f, 10.5f), new(-16, 3.2f, 10)), (new(-3.5f, 0, -11.5f), new(6.5f, 0, -7.5f))])
        {
            List<Vector3> path = grid.FindPath(from, to, crawls: true) ?? throw new TestFailedException($"no way from {from} to {to}");
            Check.That(path.Any(grid.IsLow), $"from {from} to {to}: nobody crawls");
            var brain = new BotBrain(grid, map, TestMatch.BaseContent.Weapons, BotSkill.Levels[1], 3) { Goal = new BotGoal(to, 1, false), AlwaysCrawls = true };
            var state = new PlayerState { Position = from + new Vector3(0, 0.01f, 0), Modifiers = MovementModifiers.None };
            WeaponHandling.Equip(ref state, TestMatch.BaseContent.Weapons, 0, 0);
            float low = 0, time = 0;
            for (uint i = 1; Vector3.Distance(state.Position, to) > 1.1f; i++)
            {
                time = i / 64f;
                Check.That(time < 30, $"from {from}: stuck at {state.Position}, {low:F1} s crawled");
                BotCommand command = brain.Think(new BotView(time, state, [], false));
                if (brain.WantsPath)
                {
                    brain.SearchPath(state, time);
                }

                PlayerMovement.Step(ref state, new PlayerInput(i, command.Buttons, command.Yaw, command.Pitch, 0, command.Slot), map, new MovementSettings(), 1 / 64f, 0.92f);
                low += grid.IsLow(state.Position) ? 1 / 64f : 0;
            }

            Console.WriteLine($"        {from} to {to}: {time:F1} s, {low:F1} s of it crawling");
            Check.That(low > 1.5f, $"from {from}: only {low:F1} s in the crawlway");
        }
    }

    [Test]
    public static void BotsFightInADeathmatch()
    {
        using GameServer server = Start(new GameSettings { Bots = 8, KillLimit = 0, TimeLimitSeconds = 0 });
        IScriptWorld world = server;
        Run(server, 9);
        Check.That(server.BotCount == 8 && server.PlayerCount == 0, $"{server.BotCount} bots");
        var still = new Dictionary<string, (Vector3 Position, double Since)>();
        double longest = 0;
        string who = "nobody";
        Run(server, 180, () =>
        {
            foreach (IScriptPlayer bot in world.Players.Where(bot => bot.Alive))
            {
                if (!still.TryGetValue(bot.Name, out var last) || Vector3.Distance(last.Position, bot.Position) > 1)
                {
                    still[bot.Name] = (bot.Position, world.Time);
                }

                double stood = world.Time - still[bot.Name].Since;
                if (stood > longest)
                {
                    // Seen once on GitHub and never again. The next time it should say where to look.
                    longest = stood;
                    who = $"{bot.Name} at {bot.Position}, yaw {bot.Yaw:F2}, {bot.Deaths} deaths, health {bot.Health}, weapon {bot.Weapon}, time {world.Time:F0}";
                }
            }
        });
        int kills = world.Players.Sum(bot => bot.Kills);
        Console.WriteLine($"        {kills} kills in 3 minutes, longest stand {longest:F0} s: {who}");
        Check.That(kills > 25, $"{kills} kills");
        Check.That(world.Players.Count(bot => bot.Kills > 0) >= 6, "almost everybody hits something");
        Check.That(longest < 25, $"somebody stood still for {longest:F0} s: {who}");
    }

    [Test]
    public static void HarderBotsWin()
    {
        // The same weapon for all, otherwise luck with the weapon counts more than the skill.
        List<string> others = TestMatch.BaseContent.Weapons.All.Where(weapon => weapon.Slot == 1 && weapon.Id != "base:rifle_allround").Select(weapon => weapon.Id).ToList();
        int[] kills = new int[2];
        for (int run = 0; run < 2; run++)
        {
            using GameServer server = Start(new GameSettings { Bots = 6, BotSkill = 3, KillLimit = 0, TimeLimitSeconds = 0, BannedWeapons = others });
            Run(server, 150);
            // Mixed: the number of a bot decides, and the names appear in the same order as the numbers.
            List<IScriptPlayer> bots = ((IScriptWorld)server).Players.OrderBy(bot => bot.Id).ToList();
            kills[0] += bots.Where((_, i) => (i + 1) % 3 == 0).Sum(bot => bot.Kills);
            kills[1] += bots.Where((_, i) => (i + 1) % 3 == 2).Sum(bot => bot.Kills);
        }

        Console.WriteLine($"        easy {kills[0]}, hard {kills[1]}");
        Check.That(kills[1] > kills[0] * 1.5, $"easy {kills[0]}, hard {kills[1]}");
    }

    [Test]
    public static void BotsPlayTheTacticalModeToTheEnd()
    {
        // In a short match of nine rounds the attackers may just never get that far, about once in a hundred. Not twice.
        int planted = PlayTactical();
        Check.That(planted >= 2 || planted + PlayTactical() >= 2, "the charge is used");
    }

    /// <returns>How often the charge was placed.</returns>
    private static int PlayTactical()
    {
        var log = new List<string>();
        using GameServer server = Start(new GameSettings { ModeId = "base:tactical", MapId = "base:power_plant", Bots = 10 }, log);
        IScriptWorld world = server;
        var phases = new Dictionary<string, int>();
        var endings = new List<string>();
        string last = "";
        int richest = 0;
        var throwing = new HashSet<int>();
        var taken = new Dictionary<string, int>();
        for (double minutes = 0; minutes < 45 && world.Phase != "result"; minutes += 1 / 60.0)
        {
            Run(server, 1, () =>
            {
                foreach (IScriptPlayer bot in world.Players)
                {
                    if (!bot.Alive || !bot.Weapon.StartsWith("base:grenade_", StringComparison.Ordinal))
                    {
                        throwing.Remove(bot.Id);
                    }
                    else if (throwing.Add(bot.Id))
                    {
                        taken[bot.Weapon] = taken.GetValueOrDefault(bot.Weapon) + 1;
                    }
                }

                if (world.Phase != last)
                {
                    if (world.Phase == "round_end")
                    {
                        endings.Add(last);
                    }

                    last = world.Phase;
                    phases[last] = phases.GetValueOrDefault(last) + 1;
                    richest = Math.Max(richest, world.Players.Count(bot => bot.Armor > 0));
                }
            });
        }

        int planted = phases.GetValueOrDefault("planted");
        Console.WriteLine($"        {world.GetTeamScore(1)} : {world.GetTeamScore(2)}, {phases.GetValueOrDefault("round_end")} rounds, charge placed {planted} times, grenades: {string.Join(", ", taken.Select(entry => $"{entry.Key[13..]} {entry.Value}"))}");
        Check.That(log.Count == 0, string.Join("\n", log.Take(5)));
        Check.That(world.Phase == "result", $"the match ends, {world.GetTeamScore(1)} : {world.GetTeamScore(2)}");
        Check.That(richest >= 5, "bots buy armor");
        return planted;
    }

    [Test]
    public static void BotsMakeRoomForPlayers()
    {
        using var match = new TestMatch(TestMatch.Defaults with { Bots = 3 });
        TestPlayer a = match.Join("A");
        match.RunUntil(() => a.Client.Roster.Count == 3, 5, "two bots fill up");
        Check.That(a.Client.Roster.Count(entry => entry.IsBot) == 2, "marked as bots");
        TestPlayer b = match.Join("B");
        match.RunUntil(() => a.Client.Roster.Count == 3 && a.Client.Roster.Count(entry => entry.IsBot) == 1, 3, "one leaves for the player");
        Check.That(match.Server.PlayerCount == 2, "only real players count");
        match.Run(1);
        Check.That(b.Client.GetRemotePlayers().Count == 2, "bots are visible");
    }

    internal static GameServer Start(GameSettings settings, List<string>? log = null) =>
        new(settings with { MaxPlayers = 32 }, TestMatch.BaseContent, new FakeSocket(), log: text => log?.Add(text)) { BotsWithoutPlayers = true };

    internal static void Run(GameServer server, double seconds, Action? eachTick = null, Func<bool>? stop = null)
    {
        for (int i = 0; i < seconds * server.Settings.TickRate && stop?.Invoke() != true; i++)
        {
            server.Step();
            eachTick?.Invoke();
        }
    }

    [Test]
    public static void BotsThrowFireWhereItHelpsAndNeverAtTheirOwn()
    {
        WeaponCatalog weapons = TestMatch.BaseContent.Weapons;
        const string floor = """{ "center": [0, -0.5, 0], "size": [44, 1, 44], "material": "floor" }""";
        const string walls = """, { "center": [-1.6, 1.5, -15], "size": [0.4, 3, 8], "material": "concrete" }, { "center": [1.6, 1.5, -15], "size": [0.4, 3, 8], "material": "concrete" }""";
        GameMap Map(string more) => GameMap.Parse("room", $$"""{ "boxes": [ {{floor}}{{more}} ], "spawns": [ { "position": [0, 0, 0], "yaw": 0 } ] }""");
        var target = new Vector3(0, 0, -15);
        PlayerState state = default;
        WeaponHandling.Equip(ref state, weapons, weapons.NumberOf("base:rifle_heavy"), byte.MaxValue);
        foreach (string id in new[] { "base:grenade_frag", "base:grenade_flash", "base:grenade_molotov" })
        {
            WeaponHandling.Give(ref state, weapons, weapons.NumberOf(id));
        }

        // Somebody is seen for a moment and gets out of sight. How often is which grenade taken?
        Dictionary<string, int> Throws(GameMap map, Vector3[] friends, BotGoal? goal = null)
        {
            var grid = new NavGrid(map);
            var counts = new Dictionary<string, int> { ["base:grenade_frag"] = 0, ["base:grenade_flash"] = 0, ["base:grenade_molotov"] = 0 };
            for (int seed = 0; seed < 200; seed++)
            {
                var brain = new BotBrain(grid, map, weapons, BotSkill.Levels[^1] with { GrenadeShare = 1, GrenadeMissMeters = 0 }, seed) { Friends = friends, Goal = goal };
                brain.Think(new BotView(1, state, [new BotEnemy(7, target, false)], false));
                brain.Think(new BotView(1.02, state, [], false));
                byte slot = brain.Think(new BotView(1.04, state, [], false)).Slot;
                if (slot >= WeaponHandling.FirstGrenadeSlot)
                {
                    counts[weapons[state.SlotAt(slot).Weapon].Id]++;
                }
            }

            return counts;
        }

        GameMap open = Map("");
        Dictionary<string, int> usual = Throws(open, []);
        Check.That(usual.Values.Sum() == 200 && usual.Values.All(count => count is > 40 and < 95), "all kinds: " + string.Join(", ", usual));
        Dictionary<string, int> narrow = Throws(Map(walls), []);
        Check.That(narrow["base:grenade_molotov"] > 95, "fire closes a narrow way: " + string.Join(", ", narrow));
        Dictionary<string, int> guarded = Throws(open, [], new BotGoal(target + new Vector3(1, 0, 0), 2, Use: false, Hold: true));
        Check.That(guarded["base:grenade_molotov"] > 95, "and drives away whoever is at the charge: " + string.Join(", ", guarded));
        Dictionary<string, int> close = Throws(Map(walls), [target + new Vector3(0, 0, 4)]);
        Check.That(close["base:grenade_molotov"] == 0 && close.Values.Sum() == 200, "not at team mates: " + string.Join(", ", close));
        Dictionary<string, int> busy = Throws(open, [], new BotGoal(target, 1, Use: true));
        Check.That(busy["base:grenade_molotov"] == 0, "not where the bot has to go: " + string.Join(", ", busy));
    }
}
