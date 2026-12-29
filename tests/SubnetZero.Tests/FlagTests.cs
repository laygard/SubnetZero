using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Capture the flag: taking, losing and bringing it home, the bases and matches of bots.</summary>
internal static class FlagTests
{
    private const string Mode = "base:capture_the_flag";
    private static readonly Vector3 m_BlueHome = new(-30, 0, 0);
    private static readonly Vector3 m_RedHome = new(30, 0, 0);

    [Test]
    public static void AFlagIsTakenAndBroughtHome()
    {
        (FakeWorld world, FakeWorld.FakePlayer blue, _) = Start(new() { ["flag_points"] = 2 });
        Check.That(blue.SpawnNear == m_BlueHome && world.Entities.Count == 4, "two stands with a flag each, and a side for everybody");
        blue.Position = m_RedHome + new Vector3(1, 0, 0);
        world.Run(0.2);
        Check.That(blue.Carried == "team_2" && world.Entities.Count == 3 && blue.Modifiers.Speed == 0.9f, $"the flag is on the back: {blue.Carried}, {world.Entities.Count}, {blue.Modifiers.Speed}");
        Check.That(world.Markers["base:flag_2"].Follows == blue.Id && world.Markers["base:base_2"].Status == "ctf.carried_2", "everybody knows it");
        blue.Position = m_BlueHome;
        world.Run(0.2);
        Check.That(world.GetTeamScore(1) == 1 && blue.Carried is null && blue.Modifiers.Speed == 1 && world.Entities.Count == 4 && !world.Markers.ContainsKey("base:flag_2"), "a point, and the flag is back");
        blue.Position = m_RedHome;
        world.Run(0.2);
        blue.Position = m_BlueHome;
        world.Run(0.2);
        Check.That(world.Winner == 1, "the goal");
        world.Run(11);
        Check.That(world.Phase == "running" && world.GetTeamScore(1) == 0, "the next match");
        Done(world);
    }

    [Test]
    public static void TheOwnFlagHasToBeHome()
    {
        foreach (bool needed in new[] { true, false })
        {
            (FakeWorld world, FakeWorld.FakePlayer blue, FakeWorld.FakePlayer red) = Start(new() { ["flag_home"] = needed ? 1 : 0 });
            (blue.Position, red.Position) = (m_RedHome, m_BlueHome);
            world.Run(0.2);
            red.Position = new Vector3(0, 0, 40);
            blue.Position = m_BlueHome;
            world.Run(3);
            Check.That(world.GetTeamScore(1) == (needed ? 0 : 1), $"needed {needed}: {world.GetTeamScore(1)}");
            if (needed)
            {
                Check.That(blue.Texts.Contains("ctf.wait"), "the carrier learns why");
                world.Kill(red, blue);
                Check.That(red.Carried is null, "the dead carry nothing");
                blue.Position = new Vector3(0, 0, 40);
                world.Run(0.2);
                blue.Position = m_BlueHome;
                world.Run(0.2);
                Check.That(world.GetTeamScore(1) == 1, "after it was fetched");
            }

            Done(world);
        }
    }

    [Test]
    public static void ALostFlagReturns()
    {
        (FakeWorld world, FakeWorld.FakePlayer blue, FakeWorld.FakePlayer red) = Start(new() { ["flag_return"] = 10 });
        blue.Position = m_RedHome;
        world.Run(0.2);
        blue.Position = new Vector3(5, 0, 5);
        world.Run(0.2);
        world.Kill(blue, red);
        Check.That(world.Markers["base:flag_2"].Position == new Vector3(5, 0, 5) && world.Markers["base:base_2"].Status == "ctf.dropped_2", "it lies where the carrier fell");
        world.Run(9.5);
        Check.That(world.Markers.ContainsKey("base:flag_2"), "still there");
        world.Run(1);
        Check.That(!world.Markers.ContainsKey("base:flag_2") && world.Banners[^1] == "ctf.returned_2", "back by itself");

        blue.Alive = true;
        blue.Position = m_RedHome;
        world.Run(0.2);
        blue.Position = new Vector3(5, 0, 5);
        world.Run(0.2);
        world.Leave(blue);
        Check.That(world.Markers["base:flag_2"].Follows == 0, "whoever leaves loses it");
        red.Position = new Vector3(5.5f, 0, 5);
        world.Run(0.2);
        Check.That(!world.Markers.ContainsKey("base:flag_2"), "touched by its own team");
        Done(world);
    }

    [Test]
    public static void ATeamChangeDoesNotTakeTheFlagAlong()
    {
        (FakeWorld world, FakeWorld.FakePlayer blue, _) = Start([]);
        blue.Position = m_RedHome;
        world.Run(0.2);
        blue.Team = 2;
        blue.Respawn();
        Check.That(blue.Carried is null && blue.SpawnNear == m_RedHome && world.Markers["base:base_2"].Status == "ctf.dropped_2", "it stays there");
        Done(world);
    }

    [Test]
    public static void EveryMapHasTwoBases()
    {
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values)
        {
            var grid = new NavGrid(map);
            long started = Stopwatch.GetTimestamp();
            IReadOnlyList<Vector3> bases = FairPlaces.FindBases(map, grid, 2.8f);
            double time = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            List<Vector3>? way = grid.FindPath(bases[0], bases[1]);
            Check.That(way is not null && grid.FindPath(bases[1], bases[0]) is not null, $"{map.Id}: no way");
            float length = way!.Zip(way!.Skip(1)).Sum(pair => Vector3.Distance(pair.First, pair.Second));
            Console.WriteLine($"        {map.Id}, {time:F0} ms: {bases[0]} {grid.FreeShare(bases[0], 2.8f):P0}, {bases[1]} {grid.FreeShare(bases[1], 2.8f):P0}, {length:F0} m");
            Check.That(bases.All(place => grid.FreeShare(place, 2.8f) > 0.4f), $"{map.Id}: too narrow");
            Check.That(length > 25, $"{map.Id}: only {length:F0} m apart");
        }
    }

    [Test]
    public static void ClientsSeeTheFlagOnTheBack()
    {
        using var match = new TestMatch(new GameSettings { ModeId = Mode, MapId = "base:testhall", SpawnProtectionSeconds = 0 });
        TestPlayer a = match.Join("A"), b = match.Join("B");
        match.RunUntil(() => a.Client.Alive && b.Client.Alive && b.Client.Markers.Count == 2, 5, "both bases are known");
        IScriptPlayer runner = ((IScriptWorld)match.Server).Players.Single(player => player.Id == a.Client.Session.PlayerId);
        MarkerMessage target = b.Client.Markers.Single(marker => marker.Id == $"base:base_{3 - runner.Team}");
        Vector3 home = a.Client.Markers.Single(marker => marker.Id == $"base:base_{runner.Team}").Position;
        Check.That(Vector3.Distance(runner.Position, home) < Vector3.Distance(runner.Position, target.Position), "starts on the own side");
        runner.Position = target.Position + new Vector3(0, 0.01f, 0);
        match.RunUntil(() => b.Client.GetCarried(runner.Id) is not null, 3, "the other one sees it");
        TestPlayer late = match.Join("C");
        match.RunUntil(() => late.Client.GetCarried(runner.Id) is not null, 5, "somebody who comes later as well");
        Check.That(b.Client.VisibleMarkers.Any(marker => marker.Follows == runner.Id && Vector3.Distance(marker.Position, runner.Position) < 1), "the marker is where the carrier is");
        Check.That(a.Client.VisibleMarkers.All(marker => marker.Follows == 0) && a.Client.Markers.Count == 3, "but not for the carrier");
        Check.That(a.Client.State.Modifiers.Speed == 0.9f, "the carrier is slower, and the client knows it");
        runner.Hurt(1000, null);
        match.RunUntil(() => b.Client.GetCarried(runner.Id) is null, 3, "gone");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void BotsPlayToTheEndOnSeveralMaps()
    {
        foreach (string map in new[] { "base:arena", "base:power_plant", "base:fischerdorf", "base:testhall", "base:wadi" })
        {
            var log = new List<string>();
            using GameServer server = BotTests.Start(
                new GameSettings { ModeId = Mode, MapId = map, Bots = 10, Rules = new Dictionary<string, double> { ["flag_points"] = 2, ["flag_minutes"] = 20 } }, log);
            IScriptWorld world = server;
            double seconds = 0, stolen = 0;
            for (; seconds < 1300 && world.Phase != "result"; seconds++)
            {
                BotTests.Run(server, 1);
                stolen += server.Markers.Any(marker => marker.Status.StartsWith("ctf.carried", StringComparison.Ordinal)) ? 1 : 0;
            }

            Console.WriteLine($"        {map}: {world.GetTeamScore(1)} : {world.GetTeamScore(2)} after {seconds} s, a flag on the way for {stolen} s, {world.Players.Sum(bot => bot.Kills)} kills");
            Check.That(log.Count == 0, string.Join("\n", log.Take(5)));
            Check.That(world.Phase == "result" && Math.Max(world.GetTeamScore(1), world.GetTeamScore(2)) == 2, $"{map}: a winner before the time is over");
        }
    }

    [Test]
    public static void AModeCanHaveOtherStandards()
    {
        float Wait(GameSettings settings)
        {
            using GameServer server = BotTests.Start(settings);
            return server.Settings.RespawnSeconds;
        }

        Check.That(Wait(new GameSettings { ModeId = Mode }) == 6 && Wait(new GameSettings()) == 1.5f, "only this mode waits longer");
        Check.That(Wait(new GameSettings { ModeId = Mode, RespawnSeconds = 3 }) == 3, "the host has set it");
        Check.That(Wait(new GameSettings { ModeId = Mode, Rules = new Dictionary<string, double> { ["respawn_time"] = 1.5 } }) == 1.5f, "even to the usual value");
    }

    private static (FakeWorld World, FakeWorld.FakePlayer Blue, FakeWorld.FakePlayer Red) Start(Dictionary<string, double> settings)
    {
        // This world has no zones for flags, so the mode asks the game for places.
        var world = new FakeWorld(Mode, settings);
        FakeWorld.FakePlayer blue = world.Join("A", 1), red = world.Join("B", 2);
        blue.Alive = red.Alive = true;
        blue.Position = red.Position = new Vector3(500, 0, 500);
        return (world, blue, red);
    }

    private static void Done(FakeWorld world) => Check.That(world.Errors.Count == 0, string.Join("; ", world.Errors));
}
