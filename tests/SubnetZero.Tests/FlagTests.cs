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

/// <summary>Capture the Flag: the way of the flags, the places at home and matches of bots.</summary>
internal static class FlagTests
{
    private const string Mode = "base:capture_the_flag";
    private const string BlueFlag = "base:flag_1";
    private const string RedFlag = "base:flag_2";
    private static readonly Vector3 m_Blue = FakeWorld.Homes[0], m_Red = FakeWorld.Homes[1];

    [Test]
    public static void AFlagIsTakenCarriedAndCaptured()
    {
        (FakeWorld world, FakeWorld.FakePlayer blue, FakeWorld.FakePlayer red) = Start([]);
        Check.That(world.Markers[BlueFlag].Position == m_Blue && world.Markers[RedFlag] is { Color: "team_2", Status: "", Radius: > 0 } && world.Entities.Count == 4, "both at home on their stands");
        blue.Position = m_Blue;
        world.Run(0.3);
        Check.That(world.Markers[BlueFlag].Player == 0, "nobody takes the own flag");
        blue.Position = m_Red + new Vector3(0.8f, 0, 0);
        world.Run(0.3);
        Check.That(world.Markers[RedFlag].Player == blue.Id && world.Markers[RedFlag].Status == "flag.carried_2|A", $"{world.Markers[RedFlag]}");
        Check.That(blue.Worn.Single().Value is { Color: "team_2" } && world.Entities.Count == 3 && blue.HudLines["base:flag"].Length > 0, "it is on the back and no longer on the stand");
        Check.That(blue.Texts.Contains("flag.taken|A") && red.Texts.Contains("flag.stolen|A"), "both teams hear about it");
        Check.That(world.Markers.ContainsKey("base:home_2"), "the empty home can still be found");
        blue.Position = m_Blue;
        world.Run(0.3);
        Check.That(world.GetTeamScore(1) == 1 && blue.Worn.Count == 0 && world.Markers[RedFlag] is { Player: 0, Status: "" } && world.Markers[RedFlag].Position == m_Red, "one point, and the flag is home again");
        Check.That(world.Banners.Contains("flag.captured_1|A") && !world.Markers.ContainsKey("base:home_2") && blue.HudLines["base:flag"].Length == 0, "announced and tidied up");
        Check.That(blue.Sounds.Contains("base:assets/sounds/fanfare_royal.ogg") && !red.Sounds.Contains("base:assets/sounds/fanfare_royal.ogg"), "a fanfare for the team that has the point");
        Done(world);
    }

    [Test]
    public static void AStolenFlagCanBeHiddenAndHasToBeWaitedFor()
    {
        (FakeWorld world, FakeWorld.FakePlayer blue, FakeWorld.FakePlayer red) = Start(new() { ["flag_markers"] = 0, ["flag_touch"] = 0, ["flag_speed"] = 80, ["flag_return"] = 5 });
        blue.Position = m_Red;
        world.Run(0.3);
        Check.That(!world.Markers.ContainsKey(RedFlag) && world.Markers.ContainsKey(BlueFlag), "only a flag at home is shown");
        world.Kill(blue, red);
        world.Run(0.3);
        red.Position = m_Red;
        world.Run(2);
        Check.That(!world.Markers.ContainsKey(RedFlag), "a touch does not bring it back");
        world.Run(4);
        Check.That(world.Markers.ContainsKey(RedFlag), "after the time it is home again");
        Done(world);
    }

    [Test]
    public static void TheOwnFlagHasToBeHome()
    {
        foreach (int needed in new[] { 1, 0 })
        {
            (FakeWorld world, FakeWorld.FakePlayer blue, FakeWorld.FakePlayer red) = Start(new() { ["flag_home"] = needed });
            blue.Position = m_Red;
            red.Position = m_Blue;
            world.Run(0.3);
            red.Position = new Vector3(0, 0, 50);
            blue.Position = m_Blue;
            world.Run(1);
            Check.That(world.GetTeamScore(1) == 1 - needed, $"rule {needed}: {world.GetTeamScore(1)} points");
            Check.That(blue.Texts.Count(text => text == "flag.wait") == needed, "the reason is said once");
            world.Kill(red, blue);
            world.Run(0.2);
            blue.Position = new Vector3(0, 0, 50);
            world.Run(0.3);
            Check.That(world.Markers[BlueFlag] is { Status: "", Player: 0 }, "touching the own flag brings it back");
            blue.Position = m_Blue;
            world.Run(0.3);
            Check.That(world.GetTeamScore(1) == 1, "now it counts, but only once");
            Done(world);
        }
    }

    [Test]
    public static void ALostFlagLiesOnTheGroundForAWhile()
    {
        (FakeWorld world, FakeWorld.FakePlayer blue, FakeWorld.FakePlayer red) = Start(new() { ["flag_return"] = 8 });
        FakeWorld.FakePlayer second = world.Join("C", 1);
        (second.Alive, second.Position) = (true, new Vector3(500, 0, 500));
        blue.Position = m_Red;
        world.Run(0.3);
        blue.Position = new Vector3(3, 4, 7);
        world.Run(0.3);
        world.Kill(blue, red);
        Check.That(world.Markers[RedFlag] is { Player: 0, Status: "flag.dropped_2|8" } && world.Markers[RedFlag].Position == new Vector3(3, 0, 7), $"it falls to the ground: {world.Markers[RedFlag]}");
        world.Run(3.05);
        Check.That(world.Markers[RedFlag].Status is "flag.dropped_2|5" or "flag.dropped_2|6", world.Markers[RedFlag].Status);
        second.Position = new Vector3(3, 0, 7);
        world.Run(0.2);
        Check.That(world.Markers[RedFlag].Player == second.Id, "a friend picks it up");
        world.Leave(second);
        world.Run(0.2);
        Check.That(world.Markers[RedFlag] is { Player: 0, Status: not "" }, "whoever leaves the game leaves it there");
        world.Run(8.2);
        Check.That(world.Markers[RedFlag].Position == m_Red && world.Markers[RedFlag].Status == "", "after the time it goes home by itself");
        Done(world);
    }

    [Test]
    public static void ChangingTheTeamDropsTheFlag()
    {
        (FakeWorld world, FakeWorld.FakePlayer blue, _) = Start([]);
        blue.Position = m_Red;
        world.Run(0.3);
        blue.Position = new Vector3(0, 0, 9);
        world.Run(0.3);
        blue.Team = 2;
        blue.Respawn();
        world.Run(0.1);
        Check.That(world.Markers[RedFlag] is { Player: 0 } && blue.Worn.Count == 0, "nobody carries the own flag");
        Done(world);
    }

    [Test]
    public static void TheGoalOrTheTimeEndsTheMatch()
    {
        (FakeWorld world, FakeWorld.FakePlayer blue, _) = Start(new() { ["flag_captures"] = 2 });
        for (int i = 0; i < 2; i++)
        {
            Check.That(world.Winner is null, "not yet");
            blue.Position = m_Red;
            world.Run(0.3);
            blue.Position = m_Blue;
            world.Run(0.3);
        }

        Check.That(world.Winner == 1 && world.GetTeamScore(1) == 2, $"the goal: {world.Winner}");
        world.Run(11);
        Check.That(world.Phase == "running" && world.GetTeamScore(1) == 0 && world.Entities.Count == 4, $"the next match begins with two flags and two stands, {world.Entities.Count}");
        Done(world);

        (world, _, FakeWorld.FakePlayer red) = Start(new() { ["flag_minutes"] = 1 });
        red.Position = m_Blue;
        world.Run(0.3);
        red.Position = m_Red;
        world.RunUntilPhase("result", 61);
        Check.That(world.Winner == 2, "the most captures when the time is over");
        Done(world);
    }

    [Test]
    public static void ObjectsThatDisappearAreBuiltAgain()
    {
        (FakeWorld world, _, _) = Start(new() { ["flag_minutes"] = 0 });
        world.Entities.Clear();
        world.Run(0.3);
        Check.That(world.Entities.Count == 4, "after an hour the server removes objects");
        Done(world);
    }

    [Test]
    public static void ACaptureBringsMoneyIfThereIsAShop()
    {
        (FakeWorld world, FakeWorld.FakePlayer blue, _) = Start(new() { ["shop"] = 1, ["life_money"] = 1000, ["flag_money"] = 700 });
        blue.Respawn();
        Check.That(blue.ShopOpen && blue.Money == 1000, $"{blue.Money}");
        blue.Position = m_Red;
        world.Run(0.3);
        blue.Position = m_Blue;
        world.Run(0.3);
        Check.That(blue.Money == 1700, $"{blue.Money}");
        Done(world);
    }

    [Test]
    public static void EveryMapHasAPlaceForBothFlags()
    {
        GameMap fromMod = GameMap.Parse("depot", File.ReadAllText(Path.Combine(TestMatch.ModsFolder, "examples", "example_map", "maps", "depot.json")));
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values.Append(fromMod))
        {
            var grid = new NavGrid(map);
            long started = Stopwatch.GetTimestamp();
            IReadOnlyList<Vector3> places = TeamPlaces.Find(map, grid, 3);
            double time = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            Check.That(places.Count == 2 && places.SequenceEqual(TeamPlaces.Find(map, grid, 3)), $"{map.Id}: always the same two");
            List<Vector3>? way = grid.FindPath(places[0], places[1]);
            float length = way?.Zip(way.Skip(1)).Sum(pair => Vector3.Distance(pair.First, pair.Second)) ?? 0;
            Console.WriteLine($"        {map.Id}, {time:F0} ms: {places[0]:F1} {grid.FreeShare(places[0], 3):P0}  {places[1]:F1} {grid.FreeShare(places[1], 3):P0}  way {length:F0} m");
            Check.That(length > 15, $"{map.Id}: {length:F0} m from one flag to the other");
            Check.That(places.All(place => grid.FreeShare(place, 3) > 0.45f), $"{map.Id}: too narrow");
            Check.That(places.All(place => map.IsFree(PlayerState.BoundsAt(place + new Vector3(0, 0.02f, 0), 2.4f))), $"{map.Id}: the flag sticks in something");
            Check.That(time < 3000, $"{map.Id}: {time:F0} ms");
        }
    }

    [Test]
    public static void TeamsStartAroundTheirFlagOnEveryMap()
    {
        foreach (string map in new[] { "base:arena", "base:freibad", "base:testhall", "base:power_plant" })
        {
            var log = new List<string>();
            using GameServer server = BotTests.Start(new GameSettings { ModeId = Mode, MapId = map, Bots = 12 }, log);
            BotTests.Run(server, 13);
            IScriptWorld world = server;
            IReadOnlyList<Vector3> homes = world.FindTeamPlaces(3);
            foreach (IScriptPlayer bot in world.Players)
            {
                bot.Respawn();
                float own = Vector3.Distance(bot.Position, homes[bot.Team - 1]), theirs = Vector3.Distance(bot.Position, homes[2 - bot.Team]);
                Check.That(own < theirs, $"{map}: team {bot.Team} starts {own:F0} m from the own and {theirs:F0} m from the other flag");
            }

            Check.That(log.Count == 0, string.Join("\n", log.Take(5)));
        }
    }

    [Test]
    public static void EverybodySeesWhoCarriesTheFlag()
    {
        using var match = new TestMatch(new GameSettings { ModeId = Mode, MapId = "base:arena" });
        TestPlayer a = match.Join("A"), b = match.Join("B");
        match.Run(0.5);
        IScriptWorld world = match.Server;
        IScriptPlayer carrier = world.Players.First(player => player.Id == a.Client.Session.PlayerId);
        carrier.Position = world.FindTeamPlaces(3)[2 - carrier.Team];
        match.Run(0.5);
        WornMessage worn = b.Client.GetWorn(carrier.Id).Single();
        Check.That(worn.Color == $"team_{3 - carrier.Team}" && worn.Model.Contains("flag_carried", StringComparison.Ordinal), $"{worn}");
        carrier.Position += new Vector3(3, 0, 0);
        match.Run(0.5);
        MarkerMessage marker = b.Client.OtherMarkers.Single(entry => entry.Player == carrier.Id);
        Check.That(Vector3.Distance(marker.Position, carrier.Position) < 0.3f, $"the mark follows: {marker.Position} and {carrier.Position}");
        Check.That(a.Client.OtherMarkers.All(entry => entry.Player == 0), "the carrier does not see a mark at the own head");
        TestPlayer late = match.Join("C");
        match.Run(0.5);
        Check.That(late.Client.GetWorn(carrier.Id).Count == 1, "also for somebody who joins later");
        carrier.Hurt(1000, null);
        match.Run(0.5);
        Check.That(b.Client.GetWorn(carrier.Id).Count == 0 && b.Client.Markers.All(entry => entry.Player == 0), "dropped");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void BotsStealReturnAndCapture()
    {
        int captures = 0;
        foreach ((string map, int shop) in new[] { ("base:arena", 0), ("base:wadi", 1), ("base:fischerdorf", 0), ("base:freibad", 0), ("base:switch", 0), ("base:karawanserei", 0), ("base:power_plant", 0), ("base:pegelturm", 0), ("base:borgo", 0), ("base:freight_yard", 0), ("base:skigebiet", 0), ("base:flugzeughalle", 0), ("base:uboot", 0) })
        {
            (int stolen, int blue, int red) = PlayForFlags(map, shop);
            captures += blue + red;
            // Three flags are enough to win, so a quick team does not need to steal more often.
            if (stolen >= 4 || (stolen == 3 && Math.Max(blue, red) == 3))
            {
                continue;
            }

            // Now and then the teams hold each other in the middle for a whole match, mostly in the open pool. Then both matches together need as many as two usual ones.
            int again = PlayForFlags(map, shop).Stolen;
            Check.That(stolen + again >= 8, $"{map}: bots play for the flags, {stolen} and {again} taken in two matches");
        }

        Check.That(captures >= 7, $"only {captures} captures on all maps");
    }

    private static (int Stolen, int Blue, int Red) PlayForFlags(string map, int shop)
    {
        var log = new List<string>();
        using GameServer server = BotTests.Start(new GameSettings { ModeId = Mode, MapId = map, Bots = 10, Rules = new Dictionary<string, double> { ["shop"] = shop } }, log);
        IScriptWorld world = server;
        int stolen = 0, returned = 0, carriedSeconds = 0;
        var before = new Dictionary<string, string>();
        double seconds = 0;
        for (; seconds < 600 && world.Phase != "result"; seconds += 0.25)
        {
            BotTests.Run(server, 0.25);
            foreach (MarkerMessage marker in server.Markers.Where(marker => marker.Id is BlueFlag or RedFlag))
            {
                string kind = marker.Status.Split('|')[0].Split('_')[0];
                string old = before.GetValueOrDefault(marker.Id, "");
                stolen += kind == "flag.carried" && old != kind ? 1 : 0;
                returned += kind.Length == 0 && old == "flag.dropped" ? 1 : 0;
                carriedSeconds += kind == "flag.carried" ? 1 : 0;
                before[marker.Id] = kind;
            }
        }

        Console.WriteLine($"        {map}: {world.GetTeamScore(1)} : {world.GetTeamScore(2)} after {seconds:F0} s, taken {stolen}, returned {returned}, carried {carriedSeconds / 4} s, {world.Players.Sum(bot => bot.Kills)} kills");
        Check.That(log.Count == 0, string.Join("\n", log.Take(5)));
        return (stolen, world.GetTeamScore(1), world.GetTeamScore(2));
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
