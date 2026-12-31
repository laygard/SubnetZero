using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>The animals of the base game: they stay where they belong, flee from shots and are in nobody's way.</summary>
internal static class ChickenTests
{
    /// <summary>A place counts as free as soon as a player finds any hold there, but a hen is small and would stand in the air beside the edge.</summary>
    [Test]
    public static void EveryPlaceForChickensHasGroundBelowTheMiddle()
    {
        using TestMatch match = Start();
        GameMap map = TestMatch.BaseContent.Maps["base:fischerdorf"];
        IReadOnlyList<Vector3> places = ((IScriptWorld)match.Server).FindPlaces(2000, 0, "chickens");
        Check.That(places.Count is > 400 and < 2000, $"{places.Count} places");
        // They also walk from one to the next.
        foreach (Vector3 place in places.SelectMany(place => new[] { place, place + new Vector3(0.24f, 0, 0), place - new Vector3(0.24f, 0, 0), place + new Vector3(0, 0, 0.24f), place - new Vector3(0, 0, 0.24f) }))
        {
            Check.That(!map.IsFree(new Aabb(place - new Vector3(0.05f, 0.5f, 0.05f), place + new Vector3(0.05f, 0, 0.05f))), $"no ground at {place}");
        }

        Console.WriteLine($"        {places.Count} places");
    }

    [Test]
    public static void ChickensStayInTheirZoneOnFreeGround()
    {
        using TestMatch match = Start();
        TestPlayer player = match.Join("A");
        match.Run(6);
        GameMap map = TestMatch.BaseContent.Maps["base:fischerdorf"];
        List<Aabb> zones = map.Zones.Where(zone => zone.Name == "chickens").Select(zone => zone.Bounds).ToList();
        List<RemoteEntity> animals = Animals(player);
        Check.That(animals.Count is >= 6 and <= 10, $"{animals.Count} animals");
        Dictionary<RemoteEntity, Vector3> before = animals.ToDictionary(animal => animal, animal => animal.Position);
        float farthest = 0;
        match.Run(25, () =>
        {
            foreach (RemoteEntity animal in Animals(player))
            {
                Vector3 feet = animal.Position - new Vector3(0, animal.Description.Size.Y / 2, 0);
                Check.That(zones.Any(zone => Vector3.Clamp(feet, zone.Min - new Vector3(0.3f), zone.Max + new Vector3(0.3f)) == feet), $"outside at {feet}");
                var body = new Aabb(feet + new Vector3(-0.1f, 0.05f, -0.1f), feet + new Vector3(0.1f, 0.4f, 0.1f));
                Check.That(map.IsFree(body), $"inside of a wall at {feet}");
                Check.That(!map.IsFree(new Aabb(feet - new Vector3(0.05f, 0.5f, 0.05f), feet + new Vector3(0.05f, 0, 0.05f))), $"no ground at {feet}");
                farthest = Math.Max(farthest, before.TryGetValue(animal, out Vector3 start) ? Vector3.Distance(start, animal.Position) : 0);
            }
        });
        Check.That(farthest > 0.8f, $"they walk around, at most {farthest:F1} m");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void OnlyShotsCloseByFrightenThem()
    {
        using TestMatch match = Start();
        TestPlayer player = match.Join("A");
        match.Run(5);
        IScriptWorld world = match.Server;
        RemoteEntity hen = Hens(player).First();
        // Something that goes off far away does not matter.
        Vector3 calm = hen.Position;
        world.Explode(calm + new Vector3(0, 0, 14), 3, 0, null);
        match.Run(1);
        Check.That(Vector3.Distance(calm, hen.Position) < 1.2f, $"calm, moved {Vector3.Distance(calm, hen.Position):F1} m");

        // Where a hen stands is chance, and in a corner it cannot get far. So several may show that they flee.
        var ways = new List<float>();
        foreach (RemoteEntity other in Hens(player).Take(5).ToList())
        {
            if (!player.Client.Entities.Contains(other))
            {
                continue;
            }

            Vector3 start = other.Position, shot = start + new Vector3(1.5f, 0, 0.3f);
            world.Explode(shot, 0.5f, 0, null);
            match.Run(1.2);
            if (!player.Client.Entities.Contains(other))
            {
                // It ran into the shot that was meant to frighten another one.
                continue;
            }

            ways.Add(Vector3.Distance(other.Position, shot) - Vector3.Distance(start, shot));
        }

        Check.That(ways.Count(way => way > 0.8f) >= 2, $"flee, further away in meters: {string.Join(", ", ways.Select(way => way.ToString("F1")))}");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void WhoIsHitFluttersOffAndComesBack()
    {
        using TestMatch match = Start();
        TestPlayer player = match.Join("A");
        match.Run(7);
        int before = Animals(player).Count;
        RemoteEntity hen = Hens(player).First();
        float height = hen.Position.Y;
        ((IScriptWorld)match.Server).Explode(hen.Position + new Vector3(0.3f, 0, 0), 0.6f, 0, null);
        float highest = 0;
        for (int i = 0; i < 16; i++)
        {
            match.Run(0.05);
            highest = Math.Max(highest, hen.Position.Y - height);
        }

        Check.That(highest > 0.3f, $"up in the air: {highest:F1} m");
        Check.That(player.Client.Entities.Count(entity => entity.Description.Model.EndsWith("feather.glb", StringComparison.Ordinal)) >= 4, "feathers fly");
        match.Run(2);
        Check.That(!player.Client.Entities.Contains(hen), "gone for now");
        match.Run(23);
        Check.That(Animals(player).Count >= before, $"{Animals(player).Count} of {before} are back");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    /// <summary>Also those next to a wall or a parked car.</summary>
    [Test]
    public static void EverybodyFindsAWayUp()
    {
        for (int round = 0; round < 2; round++)
        {
            using TestMatch match = Start();
            TestPlayer player = match.Join("A");
            match.Run(7);
            var highest = Hens(player).ToDictionary(hen => hen, hen => (From: hen.Position.Y, To: hen.Position.Y));
            foreach (RemoteEntity hen in highest.Keys)
            {
                ((IScriptWorld)match.Server).Explode(hen.Position + new Vector3(0.3f, 0, 0), 0.6f, 0, null);
            }

            for (int i = 0; i < 24; i++)
            {
                match.Run(0.05);
                foreach (RemoteEntity hen in highest.Keys.ToList())
                {
                    highest[hen] = highest[hen] with { To = Math.Max(highest[hen].To, hen.Position.Y) };
                }
            }

            Check.That(highest.Count > 0 && highest.All(hen => hen.Value.To - hen.Value.From > 1), string.Join(", ", highest.Select(hen => $"{hen.Value.To - hen.Value.From:F1} m at {hen.Key.Position}")));
        }
    }

    [Test]
    public static void TheHostCanSwitchThemOff()
    {
        using TestMatch without = Start(animals: false);
        TestPlayer a = without.Join("A");
        without.Run(3);
        Check.That(a.Client.Entities.Count == 0, $"{a.Client.Entities.Count} objects without the rule");
        using var elsewhere = new TestMatch(TestMatch.Defaults with { MapId = "base:arena", ModeId = "base:deathmatch" });
        TestPlayer b = elsewhere.Join("B");
        elsewhere.Run(3);
        Check.That(b.Client.Entities.Count == 0, "only on maps with a place for them");
    }

    /// <summary>An object of a script hears about the way of a bullet and about explosions, but does not stop them.</summary>
    [Test]
    public static void ObjectsNoticeShotsThatPassClose()
    {
        using var mods = new TestMods();
        mods.Add("ears", ("scripts/main.lua", """
            local near = game.spawn { position = { 1, 1.5, 0 }, size = { 0.4, 0.4, 0.4 }, lifetime = 600, senses = 3 }
            local deaf = game.spawn { position = { 1, 1.5, 1 }, size = { 0.4, 0.4, 0.4 }, lifetime = 600 }
            game.on("EntityAlarmed", function(event)
                print((event.entity.id == near.id and "near" or "other") .. " " .. tostring(event.hit) .. " " .. string.format("%.1f", event.distance)
                    .. " " .. (event.player and event.player:name() or "nobody"))
            end)
            game.after(0.5, function() game.explode { position = { 1, 1.5, 2 }, radius = 1, damage = 0 } end)
            game.after(1.5, function() game.explode { position = { 1, 1.5, 0.5 }, radius = 1, damage = 0 } end)
            game.after(2.5, function() game.explode { position = { 1, 1.5, 9 }, radius = 1, damage = 0 } end)
            """));
        using var match = new TestMatch(content: mods.Load("ears"));
        match.Join("A");
        match.Run(3.5);
        Check.That(match.Log.SequenceEqual(["[ears] near false 2.0 nobody", "[ears] near true 0.5 nobody"]), string.Join("\n", match.Log));
    }

    [Test]
    public static void BulletsPassThroughAnObjectAndFrightenIt()
    {
        using var mods = new TestMods();
        mods.Add("ears", ("scripts/main.lua", """
            -- So close that it cannot be inside of a wall, wherever the player starts
            game.after(1, function()
                local player = game.players()[1]
                local eye, look = player:eye(), player:look()
                game.spawn { position = { eye.x + look.x * 0.8, eye.y + look.y * 0.8, eye.z + look.z * 0.8 }, size = { 0.4, 0.4, 0.4 }, lifetime = 600, senses = 5 }
            end)
            game.on("EntityAlarmed", function(event) print(tostring(event.hit) .. " " .. event.player:name()) end)
            """));
        using var match = new TestMatch(content: mods.Load("ears"));
        TestPlayer player = match.Join("A");
        match.Run(2);
        player.Buttons = InputButtons.Fire;
        match.Run(0.4);
        Check.That(match.Log.Count > 0 && match.Log[0] == "[ears] true A", string.Join("\n", match.Log));
    }

    [Test]
    public static void ManyPlayersAndChickensCostLittle()
    {
        double without = Measure(false), with = Measure(true);
        Console.WriteLine($"        32 bots: {without:F2} ms per tick without animals, {with:F2} ms with them");
        Check.That(with < without + 1.5, $"{without:F2} ms and {with:F2} ms");

        static double Measure(bool animals)
        {
            var log = new List<string>();
            using GameServer server = BotTests.Start(new GameSettings { ModeId = "base:team_deathmatch", MapId = "base:fischerdorf", Bots = 32, MaxPlayers = 40, KillLimit = 0, TimeLimitSeconds = 0, Animals = animals }, log);
            BotTests.Run(server, 8);
            long start = Stopwatch.GetTimestamp();
            BotTests.Run(server, 25);
            Check.That(log.Count == 0, string.Join("\n", log.Take(5)));
            return Stopwatch.GetElapsedTime(start).TotalMilliseconds / (25 * server.Settings.TickRate);
        }
    }

    private static List<RemoteEntity> Animals(TestPlayer player) =>
        player.Client.Entities.Where(entity => entity.Description.Model.Contains("chick", StringComparison.Ordinal)).ToList();

    private static List<RemoteEntity> Hens(TestPlayer player) =>
        player.Client.Entities.Where(entity => entity.Description.Model.Contains("chicken_", StringComparison.Ordinal)).ToList();

    private static TestMatch Start(bool animals = true) =>
        new(TestMatch.Defaults with { ModeId = "base:deathmatch", MapId = "base:fischerdorf", Animals = animals, KillLimit = 0 });
}
