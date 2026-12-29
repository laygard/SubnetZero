using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>King of the hill: points, the way of the hill, the places it uses and matches of bots.</summary>
internal static class HillTests
{
    private const string Mode = "base:king_of_the_hill";
    private const string Hill = "base:hill";
    private const string Next = "base:next";

    [Test]
    public static void WhoeverIsAloneOnTheHillScores()
    {
        (FakeWorld world, FakeWorld.FakePlayer blue, FakeWorld.FakePlayer red) = Start(new() { ["hill_moves"] = 0 });
        world.Run(3);
        Check.That(world.GetTeamScore(1) == 0 && world.GetTeamScore(2) == 0 && world.Markers[Hill].Status == "hill.free", "nobody is there");
        blue.Position = world.Markers[Hill].Position + new Vector3(4.2f, 0.3f, 0);
        world.Run(10.05);
        Check.That(world.GetTeamScore(1) is 9 or 10 && world.GetTeamScore(2) == 0, $"one point for each second: {world.GetTeamScore(1)}");
        Check.That(world.Markers[Hill] is { Color: "team_1", Status: "hill.held_1" }, $"{world.Markers[Hill]}");
        red.Position = world.Markers[Hill].Position;
        int before = world.GetTeamScore(1);
        world.Run(10);
        Check.That(world.GetTeamScore(1) == before && world.GetTeamScore(2) == 0 && world.Markers[Hill].Status == "hill.contested", "nobody scores while both are there");
        world.Kill(blue, red);
        world.Run(5.05);
        Check.That(world.GetTeamScore(2) is 4 or 5 && world.Markers[Hill].Color == "team_2", $"the dead do not count: {world.GetTeamScore(2)}");
        red.Position += new Vector3(0, 4, 0);
        before = world.GetTeamScore(2);
        world.Run(3);
        Check.That(world.GetTeamScore(2) == before, "the floor above is not the hill");
        red.Position = world.Markers[Hill].Position + new Vector3(4.8f, 0, 0);
        world.Run(3);
        Check.That(world.GetTeamScore(2) == before, "outside of the ring");
        Done(world);
    }

    [Test]
    public static void TheGoalOrTheTimeEndsTheMatch()
    {
        (FakeWorld world, FakeWorld.FakePlayer blue, FakeWorld.FakePlayer red) = Start(new() { ["hill_points"] = 20, ["hill_rate"] = 2, ["hill_moves"] = 0 });
        red.Position = world.Markers[Hill].Position;
        world.Run(9);
        Check.That(world.Winner is null, "not yet");
        world.Run(2);
        Check.That(world.Winner == 2 && world.GetTeamScore(2) == 20, $"the goal: {world.Winner}, {world.GetTeamScore(2)}");
        world.Run(11);
        Check.That(world.Phase == "running" && world.GetTeamScore(2) == 0, "the next match begins");
        Done(world);

        (world, blue, _) = Start(new() { ["hill_minutes"] = 1, ["hill_moves"] = 0 });
        blue.Position = world.Markers[Hill].Position;
        world.Run(5);
        blue.Position = new Vector3(100);
        world.RunUntilPhase("result", 60);
        Check.That(world.Winner == 1, "the most points when the time is over");
        Done(world);

        (world, _, _) = Start(new() { ["hill_minutes"] = 1 });
        world.RunUntilPhase("result", 61);
        Check.That(world.Winner == 0, "a draw");
        Done(world);
    }

    [Test]
    public static void NobodyWinsWithoutOpponents()
    {
        var world = new FakeWorld(Mode, new() { ["hill_moves"] = 0 });
        FakeWorld.FakePlayer alone = world.Join("A", 1);
        alone.Alive = true;
        alone.Position = world.Markers[Hill].Position;
        world.Run(20);
        Check.That(world.GetTeamScore(1) == 0 && world.Markers[Hill].Status == "hill.held_1", "held, but without points");
        Done(world);
    }

    [Test]
    public static void TheHillMovesInAFairOrderAndSaysSoBefore()
    {
        (FakeWorld world, _, _) = Start(new() { ["hill_move_time"] = 30, ["hill_warning"] = 8, ["hill_minutes"] = 0 });
        var places = new List<Vector3> { world.Markers[Hill].Position };
        double since = world.Time;
        for (int i = 0; i < 14; i++)
        {
            while (!world.Markers.ContainsKey(Next))
            {
                Check.That(world.Time - since < 23 && world.Markers[Hill].Position == places[^1], $"it is announced in time, move {i}");
                world.Run(0.1);
            }

            Check.That(world.Time - since > 21.5 && world.Banners[^1] == "hill.moves_soon|8", $"not too early: {world.Time - since:F1} s, {world.Banners[^1]}");
            Vector3 next = world.Markers[Next].Position;
            while (world.Markers.ContainsKey(Next))
            {
                Check.That(world.Markers[Hill].Position == places[^1], "it stays until then");
                world.Run(0.1);
            }

            Check.That(world.Time - since is > 29.5 and < 31 && world.Markers[Hill].Position == next, $"after {world.Time - since:F1} s it goes where it was announced");
            since = world.Time;
            places.Add(next);
        }

        for (int i = 0; i + 5 <= places.Count; i += 5)
        {
            Check.That(places.Skip(i).Take(5).Distinct().Count() == 5, "every place once before one comes again");
        }

        Check.That(places.Zip(places.Skip(1)).All(pair => pair.First != pair.Second), "never the same place twice in a row");
        Done(world);
    }

    [Test]
    public static void ItStaysIfTheHostWantsThat()
    {
        (FakeWorld world, _, _) = Start(new() { ["hill_moves"] = 0, ["hill_move_time"] = 10, ["hill_minutes"] = 0 });
        Vector3 place = world.Markers[Hill].Position;
        world.Run(100);
        Check.That(world.Markers[Hill].Position == place && world.Banners.Count == 0, "no other place");
        Done(world);
    }

    [Test]
    public static void ZonesOfTheMapComeFirst()
    {
        var world = new FakeWorld(Mode, new() { ["hill_move_time"] = 10, ["hill_minutes"] = 0 });
        world.HillZones.AddRange([new Vector3(5, 2, 5), new Vector3(-50, 1, 9)]);
        world.Restart();
        var seen = new HashSet<Vector3>();
        for (int i = 0; i < 30; i++)
        {
            world.Run(1);
            seen.Add(world.Markers[Hill].Position);
        }

        Check.That(seen.SetEquals([new Vector3(5, 0, 5), new Vector3(-50, 0, 9)]), $"on the ground below the zones: {string.Join(", ", seen)}");
        Done(world);
    }

    [Test]
    public static void TheShopIsOpenForAMomentIfTheHostWantsIt()
    {
        (FakeWorld world, FakeWorld.FakePlayer blue, FakeWorld.FakePlayer red) = Start(new() { ["shop"] = 1, ["shop_time"] = 12, ["life_money"] = 1500, ["kill_money"] = 400, ["max_money"] = 3500 });
        blue.Respawn();
        Check.That(blue.ShopOpen && blue.Money == 1500, $"{blue.Money}");
        world.Run(6);
        blue.Respawn();
        world.Run(11);
        Check.That(blue.ShopOpen && blue.Money == 3000, "the end of an earlier life does not count");
        world.Run(2);
        Check.That(!blue.ShopOpen, "closed");
        world.Kill(red, blue, "base:smg_compact");
        Check.That(blue.Money == 3500, $"money for a kill up to the limit: {blue.Money}");
        Done(world);

        (world, blue, _) = Start([]);
        blue.Respawn();
        Check.That(!blue.ShopOpen && blue.Money == 0, "free choice");
    }

    [Test]
    public static void TheHostChoosesBetweenShopAndFreeWeapons()
    {
        foreach (bool shop in new[] { false, true })
        {
            using var match = new TestMatch(new GameSettings { ModeId = Mode, MapId = "base:testhall", Rules = new Dictionary<string, double> { ["shop"] = shop ? 1 : 0, ["life_money"] = 5000 } });
            TestPlayer player = match.Join("A");
            match.Run(0.5);
            Check.That(player.Client.Mode.Shop == shop && player.Client.Mode.FreeWeapons == !shop, "the client knows it");
            Check.That(player.Client.Own.ShopOpen == shop && player.Client.State.Primary.IsEmpty == shop, "weapons at the start");
            Check.That(player.Client.Markers.Any(marker => marker.Id == Hill && marker.Radius == 4.5f), "the hill is known to somebody who joins later");
            if (shop)
            {
                player.Client.Buy("base:rifle_allround");
                match.RunUntil(() => !player.Client.State.Primary.IsEmpty, 3, "bought");
            }
        }
    }

    [Test]
    public static void EveryMapHasFairPlaces()
    {
        GameMap fromMod = GameMap.Parse("depot", File.ReadAllText(Path.Combine(TestMatch.ModsFolder, "examples", "example_map", "maps", "depot.json")));
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values.Append(fromMod))
        {
            var grid = new NavGrid(map);
            long started = Stopwatch.GetTimestamp();
            IReadOnlyList<Vector3> places = FairPlaces.Find(map, grid, 5, 22, 4.5f);
            double time = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            Check.That(places.SequenceEqual(FairPlaces.Find(map, grid, 5, 22, 4.5f)), $"{map.Id}: always the same");
            List<IReadOnlyList<float>> sides = map.Spawns.Where(spawn => spawn.Group.Length > 0).GroupBy(spawn => spawn.Group).OrderBy(group => group.Key)
                .Select(group => grid.WalkingDistances(group.Select(spawn => spawn.Position))).ToList();
            List<(float Attack, float Defend)> ways = sides.Count < 2 ? []
                : places.Select(place => grid.Places.ToList().IndexOf(place)).Select(i => (sides[0][i], sides[1][i])).ToList();
            Console.WriteLine($"        {map.Id}, {time:F0} ms: {string.Join("  ", places.Select((place, i) => $"({place.X:F0} {place.Y:F1} {place.Z:F0}) {grid.FreeShare(place, 4.5f):P0}{(ways.Count > 0 ? $" {ways[i].Attack:F0}:{ways[i].Defend:F0} m" : "")}"))}");
            Check.That(places.Count >= 2, $"{map.Id}: only {places.Count}");
            Check.That(places.All(place => grid.FreeShare(place, 4.5f) >= 0.5f), $"{map.Id}: too narrow");
            Check.That(places.All(place => map.Spawns.Any(spawn => grid.FindPath(spawn.Position, place) is not null)), $"{map.Id}: not reachable");
            Check.That(ways.All(way => MathF.Max(way.Attack, way.Defend) < 1.6f * MathF.Min(way.Attack, way.Defend)), $"{map.Id}: far from fair");
            Check.That(ways.Count == 0 || MathF.Abs(ways[0].Attack - ways[0].Defend) < 0.25f * (ways[0].Attack + ways[0].Defend), $"{map.Id}: the first one has to be fair");
            Check.That(time < 3000, $"{map.Id}: {time:F0} ms");
        }
    }

    [Test]
    public static void BotsPlayToTheEndOnSeveralMaps()
    {
        int everContested = 0;
        foreach ((string map, int shop) in new[] { ("base:arena", 0), ("base:power_plant", 1), ("base:fischerdorf", 0), ("base:freibad", 0) })
        {
            var log = new List<string>();
            using GameServer server = BotTests.Start(
                new GameSettings { ModeId = Mode, MapId = map, Bots = 10, Rules = new Dictionary<string, double> { ["hill_points"] = 60, ["hill_move_time"] = 45, ["shop"] = shop } }, log);
            IScriptWorld world = server;
            int contested = 0, held = 0, armed = 0;
            double seconds = 0;
            for (; seconds < 600 && world.Phase != "result"; seconds++)
            {
                BotTests.Run(server, 1);
                string status = server.Markers.FirstOrDefault(marker => marker.Id == Hill)?.Status ?? "";
                contested += status == "hill.contested" ? 1 : 0;
                held += status.StartsWith("hill.held", StringComparison.Ordinal) ? 1 : 0;
                armed = Math.Max(armed, world.Players.Count(bot => bot.Alive && bot.Weapon.Contains("rifle", StringComparison.Ordinal)));
            }

            Console.WriteLine($"        {map}: {world.GetTeamScore(1)} : {world.GetTeamScore(2)} after {seconds} s, held {held} s, contested {contested} s, {world.Players.Sum(bot => bot.Kills)} kills");
            Check.That(log.Count == 0, string.Join("\n", log.Take(5)));
            Check.That(world.Phase == "result" && Math.Max(world.GetTeamScore(1), world.GetTeamScore(2)) == 60, $"{map}: a winner before the time is over");
            Check.That(held > seconds * 0.3, $"{map}: the hill matters to the bots, held {held} of {seconds} s");
            Check.That(shop == 0 || armed > 0, "bots buy weapons");
            everContested += contested;
        }

        Check.That(everContested > 0, "bots walk into a hill that is held");
    }

    private static (FakeWorld World, FakeWorld.FakePlayer Blue, FakeWorld.FakePlayer Red) Start(Dictionary<string, double> settings)
    {
        var world = new FakeWorld(Mode, settings);
        FakeWorld.FakePlayer blue = world.Join("A", 1), red = world.Join("B", 2);
        blue.Alive = red.Alive = true;
        blue.Position = red.Position = new Vector3(500, 0, 500);
        return (world, blue, red);
    }

    private static void Done(FakeWorld world) => Check.That(world.Errors.Count == 0, string.Join("; ", world.Errors));
}
