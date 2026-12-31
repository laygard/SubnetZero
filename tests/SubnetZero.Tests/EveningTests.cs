using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>The awards at the end of an evening.</summary>
internal static class EveningTests
{
    [Test]
    public static void EverybodyGetsATitleAndTheHighestNumberWins()
    {
        var players = new Dictionary<string, Tally>
        {
            ["a"] = Person("Anna", (Deed.Matches, 4), (Deed.Wins, 3), (Deed.Kills, 40), (Deed.Headshots, 9), (Deed.SelfHits, 1)),
            ["b"] = Person("Ben", (Deed.Matches, 4), (Deed.Wins, 1), (Deed.Kills, 30), (Deed.SelfHits, 7), (Deed.Falls, 2)),
            ["c"] = Person("Caro", (Deed.Matches, 4), (Deed.Kills, 1), (Deed.Deaths, 3)),
            ["d"] = Person("Dirk", (Deed.Matches, 4), (Deed.Kills, 2), (Deed.Deaths, 50)),
        };
        players["b"].Victims["d"] = 12;
        EveningSummary summary = EveningAwards.Summarize(players, 4, 3600);
        string Of(AwardKind kind) => summary.Awards.SingleOrDefault(award => award.Kind == kind)?.Name ?? "";
        Check.That(summary.Rows.Select(row => row.Name).SequenceEqual(["Anna", "Ben", "Dirk", "Caro"]), "wins first, then kills");
        Check.That(summary is { Matches: 4, Minutes: 60 }, "numbers of the evening");
        Check.That(summary.Awards[^1] is { Kind: AwardKind.Champion, Name: "Anna", Value: 3 }, "the champion comes last");
        Check.That(Of(AwardKind.SelfHits) == "Ben" && Of(AwardKind.Falls) == "Ben" && Of(AwardKind.Deaths) == "Dirk", "highest numbers");
        Check.That(Of(AwardKind.Present) == "Caro", "nobody goes home with empty hands");
        Check.That(summary.Awards.Single(award => award.Kind == AwardKind.FavouriteVictim) is { Name: "Dirk", Other: "Ben", Value: 12 }, "the favourite victim");
        Check.That(Of(AwardKind.Drownings) == "" && Of(AwardKind.Grenades) == "", "no title without a reason");
    }

    [Test]
    public static void ManyPeopleShareTheTitles()
    {
        Deed[] deeds = Enum.GetValues<Deed>();
        // One is the best in everything, all others have nothing special.
        var players = Enumerable.Range(0, 20).ToDictionary(i => $"{i}", i => Person($"Player {i:00}", [.. deeds.Select(deed => (deed, i == 7 ? 5000.0 : deed == Deed.Matches ? 1 : 0))]));
        EveningSummary summary = EveningAwards.Summarize(players, 1, 60);
        Check.That(summary.Awards.Count == EveningAwards.Most && summary.Rows.Count == EveningAwards.MostRows, "never more than fit");
        Check.That(summary.Awards.Select(award => award.Name).Distinct().Count() == EveningAwards.Most, "everybody first gets one");
        Check.That(EveningAwards.Summarize(new Dictionary<string, Tally>(), 0, 0) is { Awards.Count: 0, Rows.Count: 0 }, "nobody has played");
    }

    [Test]
    public static void AnEveningGoesOnAfterARestartButNotOnTheNextDay()
    {
        string folder = Directory.CreateTempSubdirectory("evening").FullName;
        try
        {
            string path = Path.Combine(folder, "evening.json");
            DateTime now = new(2027, 1, 1, 20, 0, 0, DateTimeKind.Utc);
            Evening Open() => new(path, clock: () => now);
            Evening first = Open();
            first.Of("a", "Anna").Kill();
            first.Of("a", "Anna").Add(Deed.FarthestKill, 40);
            first.FinishMatch([("a", "Anna", true)]);

            now = now.AddHours(2);
            Evening second = Open();
            second.Of("a", "Anna B").Kill();
            second.Of("a", "Anna B").Add(Deed.FarthestKill, 30);
            second.FinishMatch([("a", "Anna B", false)]);
            Tally sum = Open().Count(true)["a"];
            Check.That(sum.Name == "Anna B" && sum[Deed.Kills] == 2 && sum[Deed.Matches] == 2 && sum[Deed.Wins] == 1 && sum[Deed.FarthestKill] == 40, "both matches count, records are not added");
            Check.That(Open().Matches == 2, "two matches");

            now = now.AddHours(20);
            Check.That(Open() is { Matches: 0 } tomorrow && tomorrow.Count(true).Count == 0, "another evening");
            second.Of("b", "Ben").Kill();
            second.FinishMatch([("b", "Ben", true)]);
            Check.That(second.Matches == 1 && second.Count(true).Count == 1, "a server that runs all night begins again as well");

            File.WriteAllText(path, "{ broken");
            Check.That(Open().Matches == 0, "a broken file keeps nobody from playing");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Test]
    public static void TheServerCountsAndShowsEverybodyTheAwards()
    {
        using var match = new TestMatch(TestMatch.Defaults with { KillLimit = 2, TimeLimitSeconds = 0, RespawnSeconds = 0.2f, ResultSeconds = 1, EveningSeconds = 15 });
        TestPlayer anna = match.Join("Anna");
        TestPlayer ben = match.Join("Ben");
        match.RunUntil(() => anna.Client.Alive && ben.Client.Alive, 5, "both play");
        IScriptPlayer Player(TestPlayer who) => ((IScriptWorld)match.Server).Players.Single(player => player.Id == who.Client.Session.PlayerId);
        Check.That(match.Server.ShowEvening(afterMatch: true), "ordered during the match");
        // Himself with his own grenade first, then twice by Anna.
        match.Server.Explode(Player(ben).Position, 5, 30, Player(ben));
        for (int i = 0; i < 2; i++)
        {
            match.RunUntil(() => Player(ben).Alive, 5, "Ben is back");
            Player(ben).Hurt(1000, Player(anna));
        }

        match.RunUntil(() => match.Server.Evening.Matches == 1, 5, "the match is over");
        var messages = new List<ServerMessage>();
        match.RunUntil(() =>
        {
            while (ben.Client.TryGetMessage(out ServerMessage? message))
            {
                messages.Add(message!);
            }

            return messages.OfType<EveningAwardsMessage>().Any();
        }, 5, "the awards arrive");
        EveningMessage table = messages.OfType<EveningMessage>().Single();
        EveningAwardsMessage awards = messages.OfType<EveningAwardsMessage>().Single();
        Check.That(table.Rows.Count == 2 && table.Rows[0] is { Name: "Anna", Wins: 1, Kills: 2, Matches: 1 } && table.Rows[1] is { Name: "Ben", Deaths: 2 }, "the table");
        Check.That(awards.Awards[^1] is { Kind: AwardKind.Champion, Name: "Anna" } && awards.Awards.Any(award => award.Name == "Ben"), "the titles");
        Check.That(match.Server.Evening.Count(true).Values.Single(tally => tally.Name == "Ben")[Deed.SelfHits] == 1, "one hit on himself");
        Check.That(ben.Client.Match is { Phase: MatchPhase.Result, SecondsLeft: > 10 } && !match.Server.ShowsEveningAfterMatch, "the next match waits, and only this once");
    }

    /// <summary>A tournament ends by its own script, with several duels, a ring that hurts and a tree on the screen before.</summary>
    [Test]
    public static void ATournamentIsOneMatchAndTheAwardsComeAfterItsWinner()
    {
        var rules = new Dictionary<string, double> { ["duel_signup"] = 3, ["duel_pause"] = 3, ["duel_ready"] = 1, ["duel_wins"] = 1, ["duel_final_wins"] = 1 };
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = "base:duel", Bots = 0, Rules = rules, ResultSeconds = 1, EveningSeconds = 15 });
        IScriptWorld world = match.Server;
        TestPlayer[] players = [match.Join("Anna", key: 1), match.Join("Ben", key: 2), match.Join("Caro", key: 3)];
        IScriptPlayer anna = world.Players.Single(player => player.Name == "Anna");
        match.RunUntil(() => world.Phase == "duel_tree", 12, "the tree");
        Check.That(match.Server.ShowEvening(afterMatch: true), "ordered during the tournament");
        // Anna wins all of hers. The duel between the others is lost to nobody, as if by the ring. That is no fall.
        for (int duel = 0; duel < 2; duel++)
        {
            match.RunUntil(() => world.Phase == "duel", 20, "a duel");
            IScriptPlayer loser = world.Players.Last(player => player.Alive && player != anna);
            loser.Hurt(5000, anna.Alive ? anna : null);
            match.RunUntil(() => world.Phase == "duel_over", 2, "it is decided");
            Check.That(match.Server.Evening.Matches == 0, "a duel is no match");
        }

        var messages = new List<ServerMessage>();
        match.RunUntil(() =>
        {
            while (players[2].Client.TryGetMessage(out ServerMessage? message))
            {
                messages.Add(message!);
            }

            return messages.OfType<EveningAwardsMessage>().Any();
        }, 25, "the awards arrive");
        EveningMessage table = messages.OfType<EveningMessage>().Single();
        Check.That(table is { Matches: 1, Rows.Count: 3 } && table.Rows[0] is { Name: "Anna", Wins: 1, Matches: 1, Deaths: 0 } && table.Rows.Skip(1).All(row => row is { Wins: 0, Matches: 1, Deaths: 1 }), string.Join("; ", table.Rows));
        Check.That(messages.OfType<EveningAwardsMessage>().Single().Awards[^1] is { Kind: AwardKind.Champion, Name: "Anna" }, "the winner of the tournament is the champion");
        Check.That(match.Server.Evening.Count(true).Values.All(tally => tally[Deed.Falls] == 0 && tally[Deed.Drownings] == 0), "nobody has fallen");
        match.Run(2);
        Check.That(players[2].Client.Match is { Phase: MatchPhase.Result, SecondsLeft: > 8 }, "the next tournament waits");
    }

    [Test]
    public static void BotsAndOtherModesDoNotEndTheEvening()
    {
        var evening = new Evening();
        GameSettings settings = TestMatch.Defaults with { Bots = 6, BotsFillUp = false, KillLimit = 3, ResultSeconds = 1 };
        foreach (string mode in new[] { "base:deathmatch", "base:team_deathmatch" })
        {
            using var server = new GameServer(settings with { ModeId = mode }, TestMatch.BaseContent, new FakeSocket()) { Evening = evening, BotsWithoutPlayers = true };
            for (int i = 0; i < 60 * 240; i++)
            {
                server.Step();
            }

            Check.That(server.GetStatistics().Any(entry => entry.Kills > 0), "the bots have fought");
        }

        Check.That(evening.Matches == 0 && evening.Count(true).Count == 0, "bots get no titles");
        evening.Of("a", "Anna").Kill();
        using (new GameServer(settings, TestMatch.BaseContent, new FakeSocket()) { Evening = evening })
        {
        }

        Check.That(evening.Count(false)["a"][Deed.Kills] == 1 && evening.Matches == 0, "what was done in a match that was ended early counts");
    }

    [Test]
    public static void LongNamesStillFitIntoOneMessage()
    {
        string name = new('猫', TextRules.MaxPlayerNameLength);
        var writer = new PacketWriter();
        ModMessageFormat.Write(writer, new EveningMessage(3, 5, [.. Enumerable.Repeat(new EveningRow(name, 1, 2, 3, 4), EveningAwards.MostRows)]));
        Check.That(writer.Length <= ReliableStream.MaxMessageSize, "the table fits");
        Check.That(ModMessageFormat.Read(writer.Data.ToArray()) is EveningMessage { Rows.Count: > 5 } table && table.Rows[0] == new EveningRow(name, 1, 2, 3, 4), "and can be read");
        ModMessageFormat.Write(writer, new EveningAwardsMessage([.. Enumerable.Repeat(new EveningAward(AwardKind.FavouriteVictim, "Maximilian der Grosse 12", "Maximilian der Grosse 13", 9), EveningAwards.Most)], 60));
        Check.That(ModMessageFormat.Read(writer.Data.ToArray()) is EveningAwardsMessage { Awards.Count: EveningAwards.Most, Seconds: 60 }, "all titles with names of usual letters");
    }

    private static Tally Person(string name, params (Deed Deed, double Amount)[] deeds)
    {
        var tally = new Tally { Name = name };
        foreach ((Deed deed, double amount) in deeds)
        {
            tally.Add(deed, amount);
        }

        return tally;
    }
}
