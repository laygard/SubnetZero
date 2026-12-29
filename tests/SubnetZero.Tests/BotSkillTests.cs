using System;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Easy has to be easy and hard has to be hard, also after a change during the game.</summary>
internal static class BotSkillTests
{
    [Test]
    public static void StrongerBotsWinMoreOften()
    {
        // Bots 0, 3, 6 are easy, 1, 4, 7 medium and 2, 5, 8 hard.
        using GameServer server = BotTests.Start(new GameSettings { ModeId = "base:deathmatch", MapId = "base:arena", Bots = 12, BotSkill = BotSkill.Mixed, KillLimit = 0, TimeLimitSeconds = 0 });
        BotTests.Run(server, 420);
        IScriptPlayer[] bots = [.. ((IScriptWorld)server).Players.OrderBy(bot => bot.Id)];
        int[] kills = [.. Enumerable.Range(0, 3).Select(level => bots.Where((_, i) => i % 3 == level).Sum(bot => bot.Kills))];
        Console.WriteLine($"        kills: easy {kills[0]}, medium {kills[1]}, hard {kills[2]}");
        Check.That(kills[0] < kills[1] && kills[1] < kills[2], string.Join(" < ", kills));
    }

    [Test]
    public static void ANewLevelCountsForBotsThatAreAlreadyThere()
    {
        double easy = Accuracy(0, 0);
        double hard = Accuracy(2, 2);
        double changed = Accuracy(0, 2);
        double hardcore = Accuracy(BotSkill.Hardcore, BotSkill.Hardcore);
        Console.WriteLine($"        hits: easy {easy:P0}, hard {hard:P0}, changed from easy to hard {changed:P0}, hardcore {hardcore:P0}");
        Check.That(easy < hard && changed > (easy + hard) / 2 && hardcore > easy, $"{easy} {hard} {changed} {hardcore}");
    }

    private static double Accuracy(int before, int after)
    {
        var settings = new GameSettings { ModeId = "base:deathmatch", MapId = "base:arena", Bots = 10, BotSkill = before, KillLimit = 0, TimeLimitSeconds = 0 };
        using GameServer server = BotTests.Start(settings);
        BotTests.Run(server, 3);
        server.ChangeSettings(server.Settings with { BotSkill = after });
        server.ApplySettings();
        BotTests.Run(server, 180);
        // Shotguns and flames would say little about aiming.
        var rifles = server.GetStatistics().Where(entry => entry.Id.Contains("rifle") || entry.Id.Contains("smg")).ToList();
        return rifles.Sum(entry => entry.Hits) / (double)Math.Max(1, rifles.Sum(entry => entry.Shots));
    }

    [Test]
    public static void MixedNeverContainsHardcore()
    {
        Check.That(Enumerable.Range(0, 12).All(number => !BotSkill.For(BotSkill.Mixed, number).Fearless), "mixed");
        Check.That(BotSkill.For(BotSkill.Hardcore, 1).Fearless, "hardcore is the strongest level");
    }
}
