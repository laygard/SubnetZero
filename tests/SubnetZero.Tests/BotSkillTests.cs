using System;
using System.Collections.Generic;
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
        // Bots are counted from 1, so the first one is medium, the second hard and the third easy. All have the same rifle, so that only the skill counts.
        List<string> others = [.. TestMatch.BaseContent.Weapons.All.Where(weapon => weapon.Slot == 1 && weapon.Id != "base:rifle_allround").Select(weapon => weapon.Id)];
        var kills = new int[3];
        foreach (string map in new[] { "base:arena", "base:fischerdorf" })
        {
            using GameServer server = BotTests.Start(new GameSettings { ModeId = "base:deathmatch", MapId = map, Bots = 12, BotSkill = BotSkill.Mixed, KillLimit = 0, TimeLimitSeconds = 0, BannedWeapons = others });
            BotTests.Run(server, 300);
            IScriptPlayer[] bots = [.. ((IScriptWorld)server).Players.OrderBy(bot => bot.Id)];
            int[] here = [.. Enumerable.Range(0, 3).Select(level => bots.Where((_, i) => (i + 1) % 3 == level).Sum(bot => bot.Kills))];
            int[] deaths = [.. Enumerable.Range(0, 3).Select(level => bots.Where((_, i) => (i + 1) % 3 == level).Sum(bot => bot.Deaths))];
            Console.WriteLine($"        {map}: kills {string.Join("/", here)}, deaths {string.Join("/", deaths)} (easy/medium/hard)");
            for (int level = 0; level < 3; level++)
            {
                kills[level] += here[level];
            }
        }

        Check.That(kills[0] < kills[1] && kills[1] < kills[2], string.Join(" < ", kills));
    }

    [Test]
    public static void ANewLevelCountsForBotsThatAreAlreadyThere()
    {
        double easy = DamagePerShot(0, 0);
        double hard = DamagePerShot(2, 2);
        double changed = DamagePerShot(0, 2);
        double hardcore = DamagePerShot(BotSkill.Hardcore, BotSkill.Hardcore);
        Console.WriteLine($"        damage per shot: easy {easy:F1}, hard {hard:F1}, changed from easy to hard {changed:F1}, hardcore {hardcore:F1}");
        Check.That(easy < hard && changed > (easy + hard) / 2 && hardcore > hard, $"{easy} {hard} {changed} {hardcore}");
    }

    [Test]
    public static void TheWeakestBotsAreMuchWeakerThanEasyOnes()
    {
        // Against each other: how much do they shoot, how often do they hit, and how many die of it?
        (double weakShots, double weakDamage, int weakKills) = Measure(BotSkill.Beginner);
        (double easyShots, double easyDamage, int easyKills) = Measure(0);
        Console.WriteLine($"        shots {weakShots}/{easyShots}, damage per shot {weakDamage:F1}/{easyDamage:F1}, kills {weakKills}/{easyKills} (weakest/easy)");
        Check.That(weakShots < easyShots / 3 && weakDamage < easyDamage * 0.65 && weakKills < easyKills / 5, "not much weaker");
        Check.That(new GameSettings { BotSkill = BotSkill.Beginner }.Sanitized().BotSkill == BotSkill.Beginner, "the server takes another level");
        Check.That(BotSkill.For(0, 1) == BotSkill.Levels[0] && BotSkill.For(1, 1) == BotSkill.Levels[1] && BotSkill.For(2, 1) == BotSkill.Levels[2] && (BotSkill.Mixed, BotSkill.Hardcore) == (3, 4), "old numbers mean something else");
        Check.That(Enumerable.Range(0, 12).All(number => !BotSkill.For(BotSkill.Mixed, number).Clumsy), "part of the mixture");
    }

    private static (double Shots, double DamagePerShot, int Kills) Measure(int skill)
    {
        List<string> others = [.. TestMatch.BaseContent.Weapons.All.Where(weapon => weapon.Slot == 1 && weapon.Id != "base:rifle_allround").Select(weapon => weapon.Id)];
        using GameServer server = BotTests.Start(new GameSettings { ModeId = "base:deathmatch", MapId = "base:arena", Bots = 10, BotSkill = skill, KillLimit = 0, TimeLimitSeconds = 0, BannedWeapons = others });
        BotTests.Run(server, 240);
        var rifles = server.GetStatistics().Where(entry => entry.Id.Contains("rifle")).ToList();
        double shots = rifles.Sum(entry => entry.Shots);
        return (shots, rifles.Sum(entry => entry.Damage) / Math.Max(1, shots), ((IScriptWorld)server).Players.Sum(bot => bot.Kills));
    }

    private static double DamagePerShot(int before, int after)
    {
        var settings = new GameSettings { ModeId = "base:deathmatch", MapId = "base:arena", Bots = 10, BotSkill = before, KillLimit = 0, TimeLimitSeconds = 0, BannedWeapons = [.. TestMatch.BaseContent.Weapons.All.Where(weapon => weapon.Slot == 1 && weapon.Id != "base:rifle_allround").Select(weapon => weapon.Id)] };
        using GameServer server = BotTests.Start(settings);
        BotTests.Run(server, 3);
        server.ChangeSettings(server.Settings with { BotSkill = after });
        BotTests.Run(server, 180);
        // Shotguns and flames would say little about aiming.
        var rifles = server.GetStatistics().Where(entry => entry.Id.Contains("rifle") || entry.Id.Contains("smg")).ToList();
        return rifles.Sum(entry => entry.Damage) / (double)Math.Max(1, rifles.Sum(entry => entry.Shots));
    }

    [Test]
    public static void MixedNeverContainsHardcore()
    {
        Check.That(Enumerable.Range(0, 12).All(number => !BotSkill.For(BotSkill.Mixed, number).Fearless), "mixed");
        Check.That(BotSkill.For(BotSkill.Hardcore, 1).Fearless, "hardcore is the strongest level");
    }
}
