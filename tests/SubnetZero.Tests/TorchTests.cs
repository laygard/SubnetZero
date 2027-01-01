using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Torches at the weapons, and the rule that leaves no other light.</summary>
public static class TorchTests
{
    private static readonly WeaponCatalog m_Weapons = TestMatch.BaseContent.Weapons;

    [Test]
    public static void EverybodySeesTheTorchOfSomebody()
    {
        using var match = new TestMatch(TestMatch.Defaults);
        TestPlayer a = match.Join("A"), b = match.Join("B");
        ushort id = a.Client.Session.PlayerId;
        bool Seen() => b.Client.GetRemotePlayers().Any(player => player.PlayerId == id && player.Torch);
        match.Run(0.5);
        Check.That(!Seen() && !a.Client.State.Torch, "off at first");
        a.Buttons = InputButtons.Torch | InputButtons.Forward;
        match.RunUntil(() => a.Client.State.Torch && Seen(), 2, "on for both");
        a.Buttons = InputButtons.None;
        match.RunUntil(() => !a.Client.State.Torch && !Seen(), 2, "and off again");
    }

    [Test]
    public static void TheReplayOfADeathShowsTorches()
    {
        foreach (bool on in new[] { true, false })
        {
            var clip = new KillClip
            {
                Killer = 1, Victim = 2, KillerName = "A", VictimName = "B", Weapon = 0, TickRate = 64, Step = 2, FirstTick = 10, KillTick = 11,
                Views = [new KillClipView(default, 0, 0, false, true, true, 0, 0, 0, 0, 3) { Torch = on }],
                Players = [new KillClipPlayer(2, null, [new PlayerSnapshot(2, default, 0, 0, false, true, 3, true, 0, true) { Torch = !on }])],
            };
            var play = new KillClipPlayback(KillClip.Read(clip.Write())!, m_Weapons);
            Check.That(play.View.Torch == on && play.Players.Single().Torch != on, $"killer {on}");
        }
    }

    [Test]
    public static void PitchDarknessIsNightOnEveryMap()
    {
        foreach (string map in new[] { "base:uboot", "base:arena" })
        {
            using var match = new TestMatch(TestMatch.Defaults with { MapId = map, Rules = new Dictionary<string, double> { ["pitch_dark"] = 1, ["time_of_day"] = TimeOfDay.Day } });
            TestPlayer a = match.Join("A");
            match.Run(0.2);
            Check.That(a.Client.IsNight && a.Client.IsDark, $"the player knows it on {map}");
            float dark = match.Server.BotSight;
            match.Server.ChangeSettings(match.Server.Settings with { PitchDark = false, Rules = new Dictionary<string, double>() });
            match.Server.ApplySettings();
            match.Run(0.2);
            Check.That(!a.Client.IsDark && dark < match.Server.BotSight / 2, $"over after the host changed it, and bots see further: {dark}, {match.Server.BotSight}");
        }
    }

    [Test]
    public static void BotsUseTheirTorchesInTheDark()
    {
        foreach (bool dark in new[] { true, false })
        {
            using var match = new TestMatch(TestMatch.Defaults with { Bots = 3, Rules = new Dictionary<string, double> { ["pitch_dark"] = dark ? 1 : 0, ["time_of_day"] = TimeOfDay.Day } });
            TestPlayer a = match.Join("A");
            match.RunUntil(() => a.Client.GetRemotePlayers().Count(player => player.Alive) >= 2, 5, "bots are there");
            match.Run(0.5);
            Check.That(a.Client.GetRemotePlayers().Where(player => player.Alive).All(player => player.Torch == dark), $"dark: {dark}");
        }
    }
}
