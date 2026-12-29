using SubnetZero.Core;

namespace SubnetZero.Tests;

/// <summary>The special levels of the bots.</summary>
internal static class BotSkillTests
{
    [Test]
    public static void ReversedBotsGetWeakerWhenTheyScore()
    {
        BotSkill even = BotSkill.For(BotSkill.Reversed, 1, 0);
        BotSkill ahead = BotSkill.For(BotSkill.Reversed, 1, 10);
        BotSkill behind = BotSkill.For(BotSkill.Reversed, 1, -10);
        Check.That(ahead.AimErrorDegrees > even.AimErrorDegrees && even.AimErrorDegrees > behind.AimErrorDegrees, $"{ahead} {even} {behind}");
    }

    [Test]
    public static void MixedNeverContainsHardcore()
    {
        for (int number = 0; number < 12; number++)
        {
            Check.That(!BotSkill.For(BotSkill.Mixed, number, 0).Fearless, $"bot {number}");
        }

        Check.That(BotSkill.For(BotSkill.Hardcore, 1, 0).Fearless, "hardcore is the strongest level");
    }
}
