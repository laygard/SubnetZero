using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>The gun game is a script like that of any mod. It knows nothing the others do not know.</summary>
internal static class GunGameTests
{
    private const string Knife = "base:knife";

    [Test]
    public static void EveryKillGivesTheNextWeaponAndTheKnifeWins()
    {
        (FakeWorld world, FakeWorld.FakePlayer a, FakeWorld.FakePlayer b) = Start();
        var seen = new List<string>();
        for (int i = 1; i < 20; i++)
        {
            seen.Add(a.Given!);
            Kill(world, a, b, a.Given!);
        }

        Check.That(seen.Distinct().Count() == 19 && seen[0] == "base:pistol_standard" && seen[^1] == "base:machete", string.Join(", ", seen));
        Check.That(a.Given is null && world.Winner is null, "only the knife is left");
        Kill(world, a, b, "base:rifle_allround");
        Check.That(world.Winner is null && a.Kills == 19, "at the end only the knife counts");
        Kill(world, a, b, Knife);
        Check.That(world.Winner == a.Id, "the knife wins");
        Done(world);
    }

    [Test]
    public static void TheKnifeSetsTheVictimBack()
    {
        (FakeWorld world, FakeWorld.FakePlayer a, FakeWorld.FakePlayer b) = Start(new() { ["level_kills"] = 2 });
        for (int i = 0; i < 5; i++)
        {
            Kill(world, a, b, a.Given!);
        }

        Check.That(a is { Kills: 5, Given: "base:pistol_dual" }, $"two kills for each weapon, {a.Given}");
        Kill(world, b, a, Knife);
        Check.That(a.Kills == 2 && b.Kills == 1, $"back to the start of the second weapon: {a.Kills}");
        a.Respawn();
        Check.That(a.Given == "base:pistol_burst", a.Given ?? "nothing");
        a.Kills = 0;
        Kill(world, b, a, Knife);
        Check.That(a.Kills == 0, "nobody falls below the first weapon");
        Done(world);

        (world, a, b) = Start(new() { ["knife_steals"] = 0 });
        Kill(world, a, b, a.Given!);
        Kill(world, b, a, Knife);
        Check.That(a.Kills == 1, "the host can switch it off");
        Done(world);
    }

    [Test]
    public static void OrdersAndBannedWeapons()
    {
        string First(double order, params string[] banned)
        {
            var world = new FakeWorld("base:gungame", new() { ["weapon_order"] = order });
            banned.ToList().ForEach(id => world.Banned.Add(id));
            world.Restart();
            FakeWorld.FakePlayer player = world.Join("A", 0);
            player.Respawn();
            Done(world);
            return player.Given!;
        }

        Check.That(First(1) == "base:machete", "reversed, but the knife stays at the end");
        Check.That(First(0, "base:pistol_standard", "base:pistol_burst") == "base:pistol_dual", "without banned weapons");
        Check.That(Enumerable.Range(0, 12).Select(_ => First(2)).Distinct().Count() > 1, "random");
    }

    [Test]
    public static void LateGuestsStartNextToTheLastOne()
    {
        (FakeWorld world, FakeWorld.FakePlayer a, FakeWorld.FakePlayer b) = Start();
        a.Kills = 9;
        b.Kills = 4;
        FakeWorld.FakePlayer c = world.Join("C", 0);
        Check.That(c.Kills == 4, $"{c.Kills}");
        FakeWorld.FakePlayer d = world.Join("D", 0, returned: true);
        Check.That(d.Kills == 0, "whoever comes back has the own number already");
        world.Run(20 * 60 + 1);
        Check.That(world.Winner == a.Id, "the best one wins when time is over");
        Done(world);
    }

    [Test]
    public static void TeamsAreAsFarAsTheirBestPlayer()
    {
        var world = new FakeWorld("base:team_gungame", new() { ["level_kills"] = 1 });
        FakeWorld.FakePlayer a = world.Join("A", 1), b = world.Join("B", 1), c = world.Join("C", 2);
        world.Players.OfType<FakeWorld.FakePlayer>().ToList().ForEach(player => player.Respawn());
        Kill(world, a, c, a.Given!);
        Kill(world, a, c, a.Given!);
        Kill(world, b, c, b.Given!);
        Check.That(world.GetTeamScore(1) == 2 && world.GetTeamScore(2) == 0, $"{world.GetTeamScore(1)}");
        Kill(world, c, a, Knife);
        Check.That(world.GetTeamScore(1) == 1 && world.GetTeamScore(2) == 1, "the knife also costs the team something");
        a.Kills = 19;
        Kill(world, a, c, Knife);
        Check.That(world.Winner == 1, $"the team wins, {world.Winner}");
        Done(world);
    }

    [Test]
    public static void BotsPlayAGunGameToTheEnd()
    {
        var log = new List<string>();
        using GameServer server = BotTests.Start(new GameSettings { ModeId = "base:gungame", Bots = 10, BotSkill = 2 }, log);
        IScriptWorld world = server;
        var held = new HashSet<string>();
        double end = 0;
        BotTests.Run(server, 20 * 60, () =>
        {
            held.UnionWith(world.Players.Where(player => player.Alive).Select(player => player.Weapon));
            end = end == 0 && world.Phase == "result" ? world.Time : end;
        }, () => end > 0);
        Console.WriteLine($"        finished after {end / 60:F1} minutes with {held.Count} different weapons, best {world.Players.Max(player => player.Kills)}");
        Check.That(end > 0, "somebody reaches the end");
        Check.That(held.Count == 20, $"weapons seen: {held.Count}");
        Check.That(log.Count == 0, string.Join("; ", log));
    }

    private static (FakeWorld World, FakeWorld.FakePlayer A, FakeWorld.FakePlayer B) Start(Dictionary<string, double>? settings = null)
    {
        var world = new FakeWorld("base:gungame", settings);
        FakeWorld.FakePlayer a = world.Join("A", 0), b = world.Join("B", 0);
        a.Respawn();
        b.Respawn();
        return (world, a, b);
    }

    /// <summary>Counts like the server does before the script is asked.</summary>
    private static void Kill(FakeWorld world, FakeWorld.FakePlayer killer, FakeWorld.FakePlayer victim, string weapon)
    {
        killer.Alive = true;
        killer.Kills++;
        world.Kill(victim, killer, weapon);
    }

    private static void Done(FakeWorld world) => Check.That(world.Errors.Count == 0, string.Join("; ", world.Errors));
}
