using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Teams that have become uneven are made equal again.</summary>
public static class TeamTests
{
    private const string Moved = "team.moved";

    private static GameSettings Settings(string mode) => TestMatch.Defaults with { ModeId = mode, KillLimit = 0, TimeLimitSeconds = 0 };

    private static IReadOnlyList<IScriptPlayer> All(TestMatch match) => ((IScriptWorld)match.Server).Players;

    private static IScriptPlayer Of(TestMatch match, TestPlayer player) => All(match).Single(other => other.Id == player.Client.Session.PlayerId);

    private static (int Blue, int Red) Sizes(TestMatch match)
    {
        IReadOnlyList<RosterEntry> roster = match.Server.GetRoster();
        return (roster.Count(entry => entry.Team == 1), roster.Count(entry => entry.Team == 2));
    }

    private static void Leave(TestMatch match, params TestPlayer[] players)
    {
        foreach (TestPlayer player in players)
        {
            match.Players.Remove(player);
            player.Client.Dispose();
        }

        int left = match.Players.Count;
        match.RunUntil(() => match.Server.PlayerCount == left, 2, "they are gone");
    }

    /// <summary>Lets somebody die and waits for the next life.</summary>
    private static void Die(TestMatch match, TestPlayer player)
    {
        IScriptPlayer body = Of(match, player);
        body.Hurt(1000, null);
        Check.That(!body.Alive, "dead");
        match.RunUntil(() => body.Alive, 3, "alive again");
        match.Run(0.2);
    }

    private static List<string> Texts(TestPlayer player)
    {
        var texts = new List<string>();
        while (player.Client.TryGetMessage(out ServerMessage? message))
        {
            if (message is BannerMessage banner)
            {
                texts.Add(banner.Text);
            }
        }

        return texts;
    }

    /// <summary>Two in each team, then one team leaves. The first and the third are left, both in one team.</summary>
    private static (TestPlayer First, TestPlayer Last) Uneven(TestMatch match)
    {
        TestPlayer[] players = [.. "ABCD".Select(name => match.Join($"{name}"))];
        Check.That(players[0].Client.Team == players[2].Client.Team && Sizes(match) == (2, 2), "2 against 2");
        Leave(match, players[1], players[3]);
        return (players[0], players[2]);
    }

    [Test]
    public static void WhoeverCameLastChangesAfterADeathAndIsTold()
    {
        using var match = new TestMatch(Settings("base:team_deathmatch"));
        (TestPlayer first, TestPlayer last) = Uneven(match);
        byte team = first.Client.Team;
        match.Run(3.5);
        Check.That(first.Client.Team == team && last.Client.Team == team, "nobody changes in the middle of a life");
        Die(match, first);
        Check.That(first.Client.Team == team, "the first one stays");
        Texts(last);
        Die(match, last);
        Check.That(last.Client.Team == 3 - team && Sizes(match) == (1, 1), "the last one changes");
        Check.That(Texts(last).Any(text => text == $"{Moved}|{(team == 1 ? "team.red" : "team.blue")}"), "with a banner");
        Check.That(!Texts(first).Any(text => text.StartsWith(Moved, StringComparison.Ordinal)), "only for the one who has changed");
        Die(match, first);
        Check.That(Sizes(match) == (1, 1), "it stays like this");
    }

    [Test]
    public static void NobodyHasToChangeWithoutTheRuleOrAfterTheHostHasDecided()
    {
        using (var match = new TestMatch(Settings("base:team_deathmatch") with { Rules = new Dictionary<string, double> { ["balance_teams"] = 0 } }))
        {
            (TestPlayer first, TestPlayer last) = Uneven(match);
            byte team = first.Client.Team;
            match.Run(3.5);
            Die(match, last);
            Check.That(last.Client.Team == team, "the rule is off");
            last.Client.WantedTeam = (byte)(3 - team);
            match.RunUntil(() => last.Client.Team == 3 - team, 1, "changes by choice");
            last.Client.WantedTeam = team;
            match.RunUntil(() => last.Client.Team == team, 1, "and back, although both are in one team then");
        }

        using (var match = new TestMatch(Settings("base:team_deathmatch")))
        {
            TestPlayer first = match.Join("A");
            TestPlayer second = match.Join("B");
            match.Server.MoveToTeam(second.Client.Session.PlayerId, first.Client.Team);
            match.Run(3.5);
            Die(match, second);
            Check.That(second.Client.Team == first.Client.Team, "stays where the host has put them");
        }
    }

    [Test]
    public static void BotsChangeBeforePlayers()
    {
        // The number of bots is fixed, so none comes or goes to fill the gap.
        using var match = new TestMatch(Settings("base:team_deathmatch") with { Bots = 4, BotsFillUp = false });
        TestPlayer[] players = [.. "ABCDEF".Select(name => match.Join($"{name}"))];
        match.RunUntil(() => match.Server.BotCount == 4 && Sizes(match) == (5, 5), 8, "5 against 5");
        byte team = players[0].Client.Team;
        TestPlayer[] others = [.. players.Where(player => player.Client.Team != team)];
        Leave(match, others);
        TestPlayer[] left = [.. match.Players];
        Check.That(left.Length > 0 && Math.Abs(Sizes(match).Blue - Sizes(match).Red) >= 2, "uneven");
        match.Run(3.5);
        Die(match, left[^1]);
        Check.That(left.All(player => player.Client.Team == team), "no player has to change while there are bots");
        match.RunUntil(() =>
        {
            foreach (IScriptPlayer bot in All(match).Where(player => player.IsBot && player.Alive && player.Team == team))
            {
                bot.Hurt(1000, null);
            }

            return Math.Abs(Sizes(match).Blue - Sizes(match).Red) < 2;
        }, 8, "bots make it equal");
        match.Run(1);
        Check.That(left.All(player => player.Client.Team == team), "players stay");
    }

    [Test]
    public static void NewPlacesBelongToTheNewTeam()
    {
        foreach (string mode in new[] { "base:capture_the_flag", "base:king_of_the_hill" })
        {
            using var match = new TestMatch(Settings(mode) with { MapId = "base:wadi" });
            (_, TestPlayer last) = Uneven(match);
            string before = Of(match, last).SpawnGroup;
            System.Numerics.Vector3? near = Of(match, last).SpawnNear;
            match.Run(3.5);
            Die(match, last);
            Check.That(Sizes(match) == (1, 1), $"{mode}: equal");
            IScriptPlayer body = Of(match, last);
            Check.That(body.SpawnGroup != before || body.SpawnNear != near, $"{mode}: does not start with the opponents");
        }
    }

    [Test]
    public static void ModesWithRoundsWaitForTheNextRound()
    {
        var rules = new Dictionary<string, double> { ["buy_time"] = 1, ["round_time"] = 5, ["end_time"] = 1 };
        using var match = new TestMatch(Settings("base:tactical") with { MapId = "base:wadi", Rules = rules });
        TestPlayer[] players = [.. "ABCDEF".Select(name => match.Join($"{name}", waits: true))];
        IScriptWorld world = match.Server;
        match.RunUntil(() => world.Phase == "live" && All(match).Count(player => player.Alive) == 6, 15, "a round with everybody");
        byte team = players[0].Client.Team;
        TestPlayer[] leaving = [.. players.Where(player => player.Client.Team != team).Take(2)];
        Leave(match, leaving);
        Check.That(world.Phase == "live" && Math.Abs(Sizes(match).Blue - Sizes(match).Red) == 2, "3 against 1");
        // The host can apply rules at any time, that must not tear anybody out of the round.
        match.Server.ApplySettings();
        match.Run(1);
        Check.That(Math.Abs(Sizes(match).Blue - Sizes(match).Red) == 2, "nothing happens during the round");
        foreach (IScriptPlayer body in All(match).Where(player => player.Team != team))
        {
            body.Hurt(1000, null);
        }

        match.RunUntil(() => world.Phase == "buy", 10, "the next round");
        match.Run(0.3);
        Check.That(Sizes(match) == (2, 2) && players[4].Client.Team == 3 - team, "2 against 2, the last one has changed");
        Check.That(Of(match, players[4]).SpawnGroup == Of(match, match.Players.Single(player => player.Client.Team == 3 - team && player != players[4])).SpawnGroup, "with the new team");
        Check.That(Texts(players[4]).Any(text => text.StartsWith(Moved, StringComparison.Ordinal)), "with a banner");
    }

    [Test]
    public static void AMatchGoesOnAfterAWholeTeamHasLeft()
    {
        foreach ((string mode, string phase) in new[] { ("base:tactical", "buy"), ("base:prop_hunt", "hide") })
        {
            using var match = new TestMatch(Settings(mode) with { MapId = "base:wadi", Rules = new Dictionary<string, double> { ["end_time"] = 1 } });
            TestPlayer[] players = [.. "ABCD".Select(name => match.Join($"{name}", waits: true))];
            IScriptWorld world = match.Server;
            match.RunUntil(() => world.Phase == phase, 12, $"{mode}: begins");
            match.RunUntil(() => All(match).Count == 4, 5, $"{mode}: all are there");
            byte team = players[0].Client.Team;
            Leave(match, [.. players.Where(player => player.Client.Team != team)]);
            Check.That(Sizes(match) is (2, 0) or (0, 2) or (1, 1), $"{mode}: one team is left");
            match.RunUntil(() => Sizes(match) == (1, 1) && world.Phase == phase, 15, $"{mode}: 1 against 1, and it begins again");
        }
    }

    /// <summary>Loads everything like the real game and stays in front of the door.</summary>
    private static GameClient Read(TestMatch match, string name)
    {
        var client = new GameClient(match.EndPoint, name, "", match.Cache) { BuildsWorld = true };
        match.Players.Add(new TestPlayer(client));
        match.RunUntil(() => client.CanBuildWorld && client.Roster.Any(entry => entry.PlayerId == client.Session.PlayerId), 4, $"{name} has loaded everything");
        return client;
    }

    [Test]
    public static void WhoeverJoinsReadsInPeaceAndChoosesATeam()
    {
        using var match = new TestMatch(Settings("base:team_deathmatch") with { Bots = 4, BotsFillUp = false });
        match.Join("A");
        match.RunUntil(() => match.Server.BotCount == 4, 8, "bots");
        GameClient reader = Read(match, "B");
        uint tick = match.Server.Tick;
        match.Run(8);
        Check.That(reader.CanBuildWorld && match.Server.Tick > tick && All(match).All(player => player.Id != reader.Session.PlayerId), "the match goes on without the reader, who is not in it yet");
        Check.That(reader.AttackingTeam == 2, "knows which side attacks");
        byte other = (byte)(3 - match.Server.GetRoster().Single(entry => entry.PlayerId == reader.Session.PlayerId).Team);
        Check.That(reader.CanStartIn(1) && reader.CanStartIn(2), "a bot can make room in both teams");
        reader.EnterWorld(other);
        match.RunUntil(() => reader.Alive, 3, "plays");
        Check.That(reader.Team == other && reader.Life == 1, "in the wanted team, from the first life on");
        match.RunUntil(() =>
        {
            foreach (IScriptPlayer bot in All(match).Where(player => player.IsBot && player.Alive))
            {
                bot.Hurt(1000, null);
            }

            return Math.Abs(Sizes(match).Blue - Sizes(match).Red) < 2;
        }, 8, "bots make it equal");
        Check.That(reader.Team == other, "and the player stays");
    }

    [Test]
    public static void TheLargerTeamIsClosedForNewPlayers()
    {
        foreach (bool balanced in new[] { true, false })
        {
            using var match = new TestMatch(Settings("base:team_deathmatch") with { BalanceTeams = balanced });
            byte full = match.Join("A").Client.Team;
            GameClient reader = Read(match, "B");
            Check.That(reader.CanStartIn(full) != balanced && reader.CanStartIn((byte)(3 - full)), $"balanced {balanced}: shown");
            // The server does not trust what the client has shown.
            reader.EnterWorld(full);
            match.RunUntil(() => reader.Alive, 3, "plays");
            Check.That((reader.Team == full) != balanced, $"balanced {balanced}: decided");
        }
    }
}
