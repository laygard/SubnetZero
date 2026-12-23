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
        seeker.Health = 100;
        double first = world.HitDecor(seeker, 0), second = world.HitDecor(seeker, 1);
        world.Run(0.1);
        Check.That(seeker.Health == 95 && first == 10 && second == 10, $"one bullet costs once, whatever it goes through: {seeker.Health}");
        world.Fire(seeker, "base:smg_compact");
        world.Run(0.1);
        Check.That(seeker.Health == 95, "a wall costs nothing");
        world.HitDecor(seeker, 0);
        world.Hit(hider, seeker, "base:smg_compact", 20);
        world.Run(0.1);
        Check.That(seeker.Health == 95, "whoever hits a hider pays nothing");
        Check.That(world.HitDecor(hider, 0) == 0, "hiders cannot clear up");
        // The second object is a small crate at (3, 0, 40). The figure looks towards -Z.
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
        Check.That(disguise is not null && hider.Client.GetDisguise(hider.Client.Session.PlayerId) == disguise, $"both know it: {disguise}, {hider.Client.GetDisguise(hider.Client.Session.PlayerId)}, teams {a.Client.Team} {b.Client.Team}, {a.Client.Phase}, objects {Standing(seeker.Client)}, {string.Join(";", match.Log)}");
        Check.That(Standing(seeker.Client) >= 80, $"{Standing(seeker.Client)} real objects");
        TestPlayer late = match.Join("C", waits: true);
        match.RunUntil(() => late.Client.GetDisguise(hider.Client.Session.PlayerId) is not null, 10, "the late guest knows the disguise");
        match.RunUntil(() => Places(late.Client).SequenceEqual(Places(seeker.Client)), 5, "and all objects, even those that have moved");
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

    [Test]
    public static void ObjectsOfTheMapAreUsedAndSomeOfThemMove()
    {
        string[] kinds = ["base:locker", "base:mug", "base:desk", "base:trolley"];
        var world = new FakeWorld("base:prop_hunt", new() { ["props"] = 60, ["moved_props"] = 25 }, Enumerable.Range(0, 100).Select(i => kinds[i % 4]));
        FakeWorld.FakePlayer first = world.Join("A", 1);
        world.Join("B", 2);
        world.RunUntilPhase("hide", 5);
        List<ScriptDecor> Moved() => world.Decor.Where(piece => !piece.Broken && piece.Position.Z > 0).ToList();
        List<int> Missing() => world.Decor.Where(piece => piece.Broken).Select(piece => piece.Id).ToList();
        List<int> before = Missing();
        Check.That(Moved().Count == 25 && before.Count == 25, $"{Moved().Count} are somewhere else, {before.Count} are missing");
        Check.That(world.Decor.Count(piece => !piece.Broken) == 100 && Moved().All(piece => kinds.Contains(piece.Type)), "only what belongs to this map, and not more of it");
        Check.That(kinds.Any(kind => first.Costume == $"base:assets/props/{kind[5..]}.glb"), $"the first shape is one of the map: {first.Costume}");
        world.RunUntilPhase("round_end", 300);
        world.RunUntilPhase("hide", 20);
        Check.That(Missing().Count == 25 && !Missing().SequenceEqual(before), "others in the next round");
        Done(world);
    }

    [Test]
    public static void MapsWithoutEnoughDecorationGetMoreOfIt()
    {
        var empty = new FakeWorld("base:prop_hunt", new() { ["props"] = 24 });
        empty.Join("A", 1);
        empty.Join("B", 2);
        empty.RunUntilPhase("hide", 5);
        Check.That(empty.Decor.Count == 24 && empty.Decor.GroupBy(piece => piece.Type).All(group => group.Count() == 2), $"{empty.Decor.Count} objects, all of the usual kinds");
        var few = new FakeWorld("base:prop_hunt", new() { ["props"] = 24, ["moved_props"] = 0 }, Enumerable.Repeat("base:locker", 10));
        few.Join("A", 1);
        few.Join("B", 2);
        few.RunUntilPhase("hide", 5);
        Check.That(few.Decor.Count(piece => !piece.Broken) == 24 && few.Decor.All(piece => piece.Type == "base:locker"), "filled up with the same kinds");
        Done(empty);
        Done(few);
    }

    [Test]
    public static void SearchingWithBulletsClearsTheMapAtAPrice()
    {
        using var match = new TestMatch(new GameSettings
        {
            ModeId = "base:prop_hunt", MapId = "base:testhall", SpawnProtectionSeconds = 0, Rules = new Dictionary<string, double> { ["hide_time"] = 3, ["moved_props"] = 0 },
        });
        TestPlayer a = match.Join("A"), b = match.Join("B");
        match.RunUntil(() => a.Client.Phase == "live" && b.Client.Phase == "live", 20, "the search starts");
        TestPlayer seeker = a.Client.Team == 1 ? b : a;
        var world = (IScriptWorld)match.Server;
        IScriptPlayer player = world.Players.Single(entry => entry.Id == seeker.Client.Session.PlayerId);
        // A crate right in front of the eyes.
        int crate = world.AddDecor("base:crate", new Vector3(-17, 0.01f, 3), 0)!.Value;
        player.Position = new Vector3(-17, 0.01f, 6);
        (seeker.Slot, seeker.Yaw, seeker.Pitch, seeker.Buttons) = (1, 0, -0.35f, InputButtons.Fire);
        match.RunUntil(() => world.Decor[crate].Broken, 5, "the crate breaks");
        seeker.Buttons = InputButtons.None;
        match.Run(0.3);
        Check.That(player.Health < 100 && player.Health % 5 == 0 && player.Health > 0, $"it has cost health: {player.Health} left");
        Check.That(seeker.Client.Decor[crate].Gone, "the seeker sees that it is gone");
    }

    private static int Standing(GameClient client) => Enumerable.Range(0, client.Decor.Count).Count(i => !client.Decor[i].Gone);

    private static IEnumerable<Vector3> Places(GameClient client) => Enumerable.Range(0, client.Decor.Count).Where(i => !client.Decor[i].Gone).Select(i => client.Decor[i].Position);

    private static (FakeWorld World, FakeWorld.FakePlayer First, FakeWorld.FakePlayer Second) Start(Dictionary<string, double>? settings = null)
    {
        var world = new FakeWorld("base:prop_hunt", settings);
        FakeWorld.FakePlayer first = world.Join("A", 1), second = world.Join("B", 2);
        world.RunUntilPhase("hide", 5);
        return (world, first, second);
    }

    private static void Done(FakeWorld world) => Check.That(world.Errors.Count == 0, string.Join("; ", world.Errors));
}
