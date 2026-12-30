using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Roles, bodies and shops of TTT, and above all: who is told what.</summary>
internal static class TttTests
{
    private const string Role = "base:role";
    private const string Shop = "base:shop";

    [Test]
    public static void RolesFitTheNumberOfPlayers()
    {
        foreach ((int players, int traitors, int detectives) in new[] { (3, 1, 0), (7, 1, 0), (8, 2, 1), (12, 3, 1), (32, 8, 1) })
        {
            (FakeWorld world, List<FakeWorld.FakePlayer> all) = Live(players);
            List<string> roles = all.ConvertAll(player => RoleOf(world, player));
            Check.That(roles.Count(role => role == "traitor") == traitors && roles.Count(role => role == "detective") == detectives, $"{players}: {string.Join(", ", roles)}");
            Check.That(world.DroppedWeapons.Count >= players, "enough weapons on the map");
            List<string> grenades = [.. world.DroppedWeapons.Where(id => id.StartsWith("base:grenade_", StringComparison.Ordinal))];
            Check.That(grenades.Count >= players && !grenades.Contains("base:grenade_frag"), "grenades for everybody, but those that kill only from the shop of the traitors");
            Done(world);
        }
    }

    [Test]
    public static void NobodyLearnsTheRolesOfOthers()
    {
        (FakeWorld world, List<FakeWorld.FakePlayer> all) = Live(12);
        Dictionary<FakeWorld.FakePlayer, string> roles = all.ToDictionary(player => player, player => RoleOf(world, player));
        List<FakeWorld.FakePlayer> traitors = all.Where(player => roles[player] == "traitor").ToList();
        foreach (FakeWorld.FakePlayer player in all)
        {
            string told = string.Join("\n", player.Texts);
            if (roles[player] == "traitor")
            {
                Check.That(traitors.Where(other => other != player).All(other => told.Contains(other.Name)), "traitors know each other");
            }
            else
            {
                Check.That(!told.Contains("traitor") && !traitors.Any(other => told.Contains(other.Name)), $"{player.Name} was told: {told}");
            }
        }

        Check.That(world.Banners.All(text => !text.Contains("traitor")), "nothing on the screens of all");
        world.Act(traitors[0], Role, pressed: false);
        Check.That(traitors[0].HudLines.Values.All(text => text.Length == 0), "the role disappears with the key");
        Done(world);
    }

    [Test]
    public static void TraitorsWinWhenAllOthersAreDeadAndLoseWhenTimeRunsOut()
    {
        (FakeWorld world, List<FakeWorld.FakePlayer> all) = Live(4);
        FakeWorld.FakePlayer traitor = all.Single(player => RoleOf(world, player) == "traitor");
        foreach (FakeWorld.FakePlayer other in all.Where(player => player != traitor))
        {
            Check.That(world.Phase == "live", "not over yet");
            world.Kill(other, traitor);
        }

        Check.That(world.Phase == "round_end" && world.Banners[^1] == "ttt.win.traitor", world.Banners[^1]);
        world.RunUntilPhase("live");
        Check.That(all.All(player => player.Alive), "everybody is back in the next round");
        world.RunUntilPhase("round_end", 301);
        Check.That(world.Banners[^1] == "ttt.win.innocent", "time runs out");
        world.RunUntilPhase("live");
        world.Kill(all.Single(player => RoleOf(world, player) == "traitor"), all[0]);
        Check.That(world.Phase == "round_end" && world.Banners[^1] == "ttt.win.innocent", "the last traitor is gone");
        Done(world);
    }

    [Test]
    public static void BodiesTellRoleWeaponAndTime()
    {
        (FakeWorld world, List<FakeWorld.FakePlayer> all) = Live(8);
        FakeWorld.FakePlayer victim = all.First(player => RoleOf(world, player) == "innocent");
        FakeWorld.FakePlayer finder = all.First(player => player != victim && RoleOf(world, player) == "innocent");
        FakeWorld.FakePlayer traitor = all.First(player => RoleOf(world, player) == "traitor");
        victim.Position = new Vector3(5, 0, 5);
        world.Kill(victim, traitor, "base:rifle_heavy");
        Check.That(world.Entities.Count == 1, "a body lies there");
        world.Run(12);
        finder.Texts.Clear();
        finder.Position = new Vector3(20, 0, 5);
        world.Use(finder);
        Check.That(finder.Texts.Count == 0, "too far away");
        finder.Position = new Vector3(6, 0, 5);
        world.Use(finder);
        Check.That(finder.Texts.Contains($"ttt.body|{victim.Name}|ttt.role.innocent") && finder.Texts.Contains("ttt.body_details|weapon.rifle_heavy|12"), string.Join("; ", finder.Texts));
        Check.That(finder.Texts.All(text => !text.Contains(traitor.Name)), "the body does not say who it was");
        Check.That(traitor.Texts.Contains($"ttt.found|{finder.Name}|{victim.Name}|ttt.role.innocent"), "everybody hears about it");
        Done(world);
    }

    [Test]
    public static void ShopsAreOnlyForThoseWhoHaveOne()
    {
        (FakeWorld world, List<FakeWorld.FakePlayer> all) = Live(8);
        FakeWorld.FakePlayer innocent = all.First(player => RoleOf(world, player) == "innocent");
        FakeWorld.FakePlayer traitor = all.First(player => RoleOf(world, player) == "traitor");
        FakeWorld.FakePlayer detective = all.First(player => RoleOf(world, player) == "detective");
        world.Act(innocent, Shop);
        Check.That(innocent.OpenMenu == 0, "no shop for the innocent");
        world.Act(traitor, Shop);
        world.Choose(traitor, 3);
        Check.That(traitor.Items.Contains("ttt:blade"), "bought for both points");
        world.Act(traitor, Shop);
        world.Choose(traitor, 1);
        Check.That(traitor.Armor == 0, "nothing left to pay with");
        Check.That(world.Hit(detective, traitor, "base:knife", 45) == 1000 && world.Hit(detective, traitor, "base:knife", 45) == 45, "works exactly once");
        world.Act(detective, Shop);
        world.Choose(detective, 3);
        world.Kill(innocent, traitor);
        detective.Position = innocent.Position;
        world.Use(detective);
        Check.That(detective.Texts.Any(text => text.StartsWith("ttt.tracks|", StringComparison.Ordinal) && text.Contains(traitor.Name)), "the tracks name two, one of them is right");
        Done(world);
    }

    [Test]
    public static void NoDamageBeforeTheRolesAreSetAndLateGuestsWait()
    {
        var world = new FakeWorld("base:ttt");
        FakeWorld.FakePlayer a = world.Join("A", 0), b = world.Join("B", 0);
        world.Run(5);
        Check.That(world.Phase == "waiting", "two are not enough");
        world.Join("C", 0);
        world.RunUntilPhase("prepare", 5);
        Check.That(world.Hit(a, b, "base:knife", 50) == 0, "peace while looking for weapons");
        world.RunUntilPhase("live", 60);
        Check.That(world.Hit(a, b, "base:knife", 50) == 50, "now it counts");
        FakeWorld.FakePlayer late = world.Join("D", 0);
        Check.That(!late.Alive, "waits for the next round");
        Done(world);
    }

    /// <summary>The real server, looked at from the outside: what is in the packets?</summary>
    [Test]
    public static void KillsStaySecretInTheNetwork()
    {
        using var match = new TestMatch(new GameSettings { ModeId = "base:ttt", MapId = "base:arena", Rules = new Dictionary<string, double> { ["prepare_time"] = 3, ["min_players"] = 3 } });
        TestPlayer[] players = [match.Join("A"), match.Join("B"), match.Join("C"), match.Join("D")];
        match.RunUntil(() => players.All(player => player.Client.Phase == "live"), 20, "the roles are set");
        IScriptWorld world = match.Server;
        IScriptPlayer a = world.Players.Single(player => player.Name == "A"), b = world.Players.Single(player => player.Name == "B");
        players.ToList().ForEach(player => player.Hits.Clear());
        b.Hurt(1000, a);
        match.Run(1);
        foreach (TestPlayer player in players)
        {
            Check.That(player.Client.Roster.All(entry => entry is { Kills: 0, Deaths: 0 }), $"{player.Client.Session.PlayerId}: numbers in the list of players");
            bool shooter = player == players[0], victim = player == players[1];
            Check.That(player.Hits.Count == (shooter || victim ? 1 : 0), $"{player.Hits.Count} hits");
            Check.That(!victim || player.Hits[0].ShooterId == 0, "the victim does not learn who it was");
        }
    }

    private static (FakeWorld World, List<FakeWorld.FakePlayer> Players) Live(int count)
    {
        var world = new FakeWorld("base:ttt");
        List<FakeWorld.FakePlayer> players = Enumerable.Range(0, count).Select(i => world.Join($"Player{i:00}x", 0)).ToList();
        world.RunUntilPhase("live", 60);
        return (world, players);
    }

    /// <summary>Asks the way a player does: with the key.</summary>
    private static string RoleOf(FakeWorld world, FakeWorld.FakePlayer player)
    {
        world.Act(player, Role);
        return player.HudLines["base:role"].Replace("ttt.you.", "");
    }

    private static void Done(FakeWorld world) => Check.That(world.Errors.Count == 0, string.Join("; ", world.Errors));
}
