using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;

namespace SubnetZero.Tests;

public static class KillStreakTests
{
    [Test]
    public static void QuickKillsAreCalledOut()
    {
        var streaks = new KillStreaks();
        string all = string.Join(' ', Enumerable.Range(0, 4).Select(i => streaks.Kill(10 + (i * 3.9), true).SingleOrDefault((StreakCall)(-1))));
        Check.That(all == "-1 DoubleKill MultiKill UltraKill", $"each kill gives time for the next: {all}");
        Check.That(streaks.Kill(22, true).SequenceEqual([StreakCall.MonsterKill, StreakCall.KillingSpree]), "the fifth is both");
        Check.That(streaks.Kill(23, true).SequenceEqual([StreakCall.MonsterKill]), "more than a monster there is not");
        Check.That(streaks.Kill(27.1, true).Count == 0, "too late");
        Check.That(streaks.Kill(27.1, true).SequenceEqual([StreakCall.DoubleKill]), "two at once");
    }

    [Test]
    public static void KillsWithoutDyingAreCalledOutEveryFive()
    {
        var streaks = new KillStreaks();
        double now = 0;
        List<StreakCall> Kills(int count, bool alive = true) => [.. Enumerable.Range(0, count).SelectMany(_ => streaks.Kill(now += 10, alive))];
        Check.That(Kills(30).SequenceEqual([StreakCall.KillingSpree, StreakCall.Rampage, StreakCall.Dominating, StreakCall.Unstoppable, StreakCall.Godlike, StreakCall.Godlike]), "one step every five");
        streaks.Die();
        Check.That(Kills(3, alive: false).Count == 0 && Kills(4).Count == 0, "a grenade after the own death does not count for the next life");
        Check.That(Kills(1).SequenceEqual([StreakCall.KillingSpree]), "begins again");
        streaks.Reset();
        Check.That(streaks.Kill(now + 1, true).Count == 0, "a new match begins with nothing");
    }
}
