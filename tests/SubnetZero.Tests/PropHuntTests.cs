using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Hiding, searching and disguises.</summary>
internal static class PropHuntTests
{
    [Test]
    public static void SeekersWaitBlindWhileTheOthersHide()
    {
        (FakeWorld world, FakeWorld.FakePlayer hider, FakeWorld.FakePlayer seeker) = Start();
        Check.That(world.Phase == "hide" && hider.Costume is not null && !hider.Covered, "the hider is an object");
        Check.That(seeker is { Costume: null, Covered: true, Frozen: true }, "the seeker sees nothing");
        Check.That(world.Hit(hider, seeker, "base:smg_compact", 20) == 0, "nobody gets hurt yet");
        world.RunUntilPhase("live", 31);
        Check.That(!seeker.Covered && !seeker.Frozen, "off they go");
        Check.That(world.Hit(hider, seeker, "base:smg_compact", 20) == 20 && world.Hit(seeker, hider, "base:knife", 45) == 0, "only seekers can hurt");
        Done(world);
    }

    [Test]
    public static void SidesChangeAfterEveryRound()
    {
        (FakeWorld world, FakeWorld.FakePlayer a, FakeWorld.FakePlayer b) = Start();
        world.RunUntilPhase("live", 31);
        world.Kill(a, b);
        Check.That(world.Phase == "round_end" && world.GetTeamScore(2) == 1, "found");
        world.RunUntilPhase("hide", 10);
        Check.That(b.Costume is not null && a is { Costume: null, Alive: true }, "now the other way round");
        world.RunUntilPhase("round_end", 215);
        Check.That(world.GetTeamScore(2) == 2, "not found in time");
        for (int i = 3; i <= 6; i++)
        {
            world.RunUntilPhase("live", 60);
            world.RunUntilPhase("round_end", 200);
        }

        world.Run(8);
        Check.That(world.Winner == 2, $"after six rounds: {world.GetTeamScore(1)} : {world.GetTeamScore(2)}, winner {world.Winner}");
        Done(world);
    }

    [Test]
    public static void WrongShotsCostHealth()
    {
        (FakeWorld world, FakeWorld.FakePlayer hider, FakeWorld.FakePlayer seeker) = Start();
        world.RunUntilPhase("live", 31);
        // The first object is a crate at (0, 0, 40). The figure looks towards -Z.
        seeker.Position = new Vector3(0, -1.2f, 46);
        seeker.Yaw = 0;
        seeker.Health = 100;
        world.Fire(seeker, "base:smg_compact");
        Check.That(seeker.Health == 95, $"{seeker.Health}");
        seeker.Yaw = MathF.PI;
        world.Fire(seeker, "base:smg_compact");
        Check.That(seeker.Health == 95, "a wall costs nothing");
        hider.Yaw = 0;
        hider.Position = new Vector3(3, -1.2f, 44);
        string? before = hider.Costume;
        world.Use(hider);
        Check.That(hider.Costume == "base:assets/props/crate_small.glb", $"{before} -> {hider.Costume}");
        Done(world);
    }

    [Test]
    public static void HidersMakeSounds()
    {
        (FakeWorld world, FakeWorld.FakePlayer hider, _) = Start(new() { ["taunt_time"] = 10 });
        world.RunUntilPhase("live", 31);
        int before = world.Sounds.Count;
        world.Run(60);
        Check.That(world.Sounds.Count - before is >= 5 and <= 7, $"{world.Sounds.Count - before} sounds in a minute");
        world.Act(hider, "base:taunt");
        world.Act(hider, "base:taunt");
        Check.That(world.Sounds.Count - before is >= 6 and <= 8, "own sounds, but not without a pause");
        Done(world);
    }

    [Test]
    public static void DisguisesAreHitWhereTheyAreSeen()
    {
        GameMap map = TestMatch.BaseContent.Maps["base:testhall"];
        Weapon weapon = TestMatch.BaseContent.Weapons.All.First(candidate => candidate.Id == "base:rifle_allround");
        Vector3 place = map.Spawns[0].Position;
        bool Hits(float height, Vector3 size) =>
            HitTest.Trace(map, place + new Vector3(0, height, 1.2f), new Vector3(0, 0, -1), weapon, [new PlayerPose(7, place, false, size)]).PlayerId == 7;
        Check.That(Hits(1.6f, default) && !Hits(1.6f, new Vector3(0.4f, 0.6f, 0.4f)), "no head above a small object");
        Check.That(Hits(0.3f, new Vector3(0.4f, 0.6f, 0.4f)), "but the object itself");
    }

    [Test]
    public static void EverybodySeesTheDisguiseEvenLateGuests()
    {
        using var match = new TestMatch(new GameSettings { ModeId = "base:prop_hunt", MapId = "base:arena", Rules = new Dictionary<string, double> { ["hide_time"] = 60 } });
        TestPlayer a = match.Join("A"), b = match.Join("B");
        match.RunUntil(() => a.Client.Phase == "hide" && b.Client.Phase == "hide", 20, "a round starts");
        match.Run(1);
        TestPlayer hider = a.Client.Team == 1 ? a : b, seeker = hider == a ? b : a;
        DisguiseMessage? disguise = seeker.Client.GetDisguise(hider.Client.Session.PlayerId);
        Check.That(disguise is not null && hider.Client.GetDisguise(hider.Client.Session.PlayerId) == disguise, $"both know it: {disguise}, {hider.Client.GetDisguise(hider.Client.Session.PlayerId)}, teams {a.Client.Team} {b.Client.Team}, {a.Client.Phase}, objects {seeker.Client.Entities.Count}, {string.Join(";", match.Log)}");
        Check.That(seeker.Client.Entities.Count >= 80, $"{seeker.Client.Entities.Count} real objects");
        TestPlayer late = match.Join("C", waits: true);
        match.RunUntil(() => late.Client.GetDisguise(hider.Client.Session.PlayerId) is not null, 10, "the late guest knows the disguise");
        ((IScriptWorld)match.Server).Players.Single(player => player.Id == hider.Client.Session.PlayerId).Disguise(null, default);
        match.RunUntil(() => seeker.Client.GetDisguise(hider.Client.Session.PlayerId) is null, 5, "the disguise is gone");
    }

    [Test]
    public static void ModesWithoutBotsGetNone()
    {
        using GameServer server = BotTests.Start(new GameSettings { ModeId = "base:ttt", Bots = 6 });
        BotTests.Run(server, 5);
        Check.That(server.BotCount == 0, $"{server.BotCount} bots");
    }

    private static (FakeWorld World, FakeWorld.FakePlayer First, FakeWorld.FakePlayer Second) Start(Dictionary<string, double>? settings = null)
    {
        var world = new FakeWorld("base:prop_hunt", settings);
        FakeWorld.FakePlayer first = world.Join("A", 1), second = world.Join("B", 2);
        world.RunUntilPhase("hide", 5);
        return (world, first, second);
    }

    private static void Done(FakeWorld world) => Check.That(world.Errors.Count == 0, string.Join("; ", world.Errors));
}
