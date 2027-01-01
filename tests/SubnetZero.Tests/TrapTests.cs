using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>The surprises of the rule "traps".</summary>
internal static class TrapTests
{
    [Test]
    public static void TrapsOnlyLieAroundIfTheHostWantsThem()
    {
        using TestMatch without = Start(0);
        TestPlayer a = without.Join("A");
        without.Run(3);
        Check.That(a.Client.Entities.Count == 0, $"{a.Client.Entities.Count} objects without the rule");

        using TestMatch match = Start(12);
        TestPlayer b = match.Join("B");
        match.Run(4);
        List<Vector3> places = b.Client.Entities.Select(entity => entity.Position).ToList();
        Check.That(places.Count >= 10, $"{places.Count} of 12 traps");
        Check.That(b.Client.State.Position is Vector3 start && places.All(place => Vector3.Distance(place, start) > 3.5f), "none at the starting place");
        Check.That(places.All(place => places.Count(other => Vector3.Distance(place, other) < 1) == 1), "not on top of each other");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void EveryTrapDoesSomethingAndComesBack()
    {
        var seen = new HashSet<string>();
        foreach (int seed in Enumerable.Range(0, 3))
        {
            using TestMatch match = Start(20);
            TestPlayer player = match.Join("A");
            match.Run(3);
            IScriptPlayer body = ((IScriptWorld)match.Server).Players.Single();
            for (int i = 0; i < 24; i++)
            {
                if (player.Client.Entities.Count == 0)
                {
                    match.Run(2);
                    continue;
                }

                if (!body.Alive)
                {
                    match.Run(2.5);
                    continue;
                }

                body.Health = 100;
                RemoteEntity entity = player.Client.Entities.First();
                body.Position = entity.Position;
                match.Run(0.3);
                Check.That(!player.Client.Entities.Contains(entity), $"{entity.Description.Model} is used up");
                seen.Add(entity.Description.Model ?? "");
                match.Run(1.8);
            }

            // Whoever was caught can walk again.
            match.Run(3);
            Check.That(!body.Frozen, "free again");
            match.Run(14);
            Check.That(player.Client.Entities.Count >= 15, $"{player.Client.Entities.Count} are back");
            Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
        }

        Check.That(seen.Count == 6, string.Join(", ", seen));
    }

    [Test]
    public static void AnAlarmPointsAtWhoeverHasSetItOff()
    {
        bool found = false;
        for (int attempt = 0; attempt < 8 && !found; attempt++)
        {
            using TestMatch match = Start(20);
            TestPlayer player = match.Join("A"), other = match.Join("B");
            match.Run(3);
            if (player.Client.Entities.FirstOrDefault(entity => entity.Description.Model?.Contains("trap_alarm", StringComparison.Ordinal) == true) is not RemoteEntity trap)
            {
                continue;
            }

            found = true;
            IScriptPlayer body = ((IScriptWorld)match.Server).Players.Single(entry => entry.Name == "A");
            Check.That(other.Client.Markers.Count == 0, "nobody is marked before");
            body.Position = trap.Position;
            match.Run(0.6);
            Check.That(other.Client.OtherMarkers.Single() is { Arrow: true } marker && marker.Player == body.Id, "the others see the arrow");
            Check.That(player.Client.OtherMarkers.Count == 0 && player.Client.WorldMarkers.Single().Arrow, "the player only sees it when looking up");
            match.Run(8);
            Check.That(other.Client.Markers.Count == 1, "it stays for a while");
            match.Run(2.5);
            Check.That(other.Client.Markers.Count == 0 && player.Client.Markers.Count == 0, "and goes away");
            Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
        }

        Check.That(found, "there was an alarm");
    }

    [Test]
    public static void TheArrowOfAnAlarmGoesWithTheDead()
    {
        bool found = false;
        for (int attempt = 0; attempt < 8 && !found; attempt++)
        {
            using TestMatch match = new(TestMatch.Defaults with { ModeId = "base:deathmatch", MapId = "base:arena", Traps = 20, KillLimit = 0, SpawnProtectionSeconds = 0 });
            TestPlayer player = match.Join("A"), other = match.Join("B");
            match.Run(3);
            if (player.Client.Entities.FirstOrDefault(entity => entity.Description.Model?.Contains("trap_alarm", StringComparison.Ordinal) == true) is not RemoteEntity trap)
            {
                continue;
            }

            found = true;
            IScriptPlayer body = ((IScriptWorld)match.Server).Players.Single(entry => entry.Name == "A");
            body.Position = trap.Position;
            match.Run(0.6);
            Check.That(other.Client.Markers.Count == 1, "marked");
            body.Hurt(1000, null);
            match.Run(0.6);
            Check.That(other.Client.Markers.Count == 0, $"no arrow above the dead, alive: {body.Alive}, health: {body.Health}");
        }

        Check.That(found, "there was an alarm");
    }

    [Test]
    public static void BotsPlayWithTraps()
    {
        var log = new List<string>();
        using GameServer server = BotTests.Start(new GameSettings { ModeId = "base:tactical", MapId = "base:switch", Bots = 10, Traps = 15 }, log);
        BotTests.Run(server, 240);
        IScriptWorld world = server;
        Check.That(world.GetTeamScore(1) + world.GetTeamScore(2) >= 1, "rounds end");
        Check.That(log.Count == 0, string.Join("\n", log.Take(5)));
    }

    private static TestMatch Start(int traps) => new(TestMatch.Defaults with { ModeId = "base:deathmatch", MapId = "base:arena", Traps = traps, KillLimit = 0 });
}
