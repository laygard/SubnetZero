using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>The rule "watcher": whoever dies first annoys the living.</summary>
internal static class WatcherTests
{
    private const string Effect = "base:watcher";

    [Test]
    public static void TheFirstDeadAnnoysEverybodyInTurn()
    {
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = "base:deathmatch", KillLimit = 0, Watcher = true, WatcherSeconds = 22, WatcherEffectSeconds = 3 });
        TestPlayer anna = match.Join("Anna");
        match.Join("Ben");
        match.Join("Cem");
        match.Run(0.3);
        IScriptPlayer Find(string name) => ((IScriptWorld)match.Server).Players.First(player => player.Name == name);
        var menus = new List<MenuMessage>();
        void Read()
        {
            while (anna.Client.TryGetMessage(out ServerMessage? message))
            {
                if (message is MenuMessage menu)
                {
                    menus.Add(menu);
                }
            }
        }


        Find("Anna").Hurt(1000, null);
        match.Run(0.3);
        // The second one is no Watcher and comes back as usual.
        Find("Ben").Hurt(1000, null);
        match.Run(1.5);
        Check.That(!Find("Anna").Alive && Find("Ben").Alive, "only the Watcher stays out");

        var hit = new List<string>();
        var effects = new[] { 1, 5, 9 };
        foreach (int effect in effects)
        {
            // Too early does nothing, later it opens the menu.
            menus.Clear();
            match.RunUntil(() =>
            {
                if (menus.Count == 0)
                {
                    anna.Client.HeldActions = 0;
                    match.Run(0.1);
                    anna.Press(Effect);
                    match.Run(0.1);
                }

                Read();
                return menus.Count == 1;
            }, 9, "the list of players");
            string[] names = [.. menus[0].Items.Skip(1)];
            Check.That(names.Length > 0 && (hit.Count == 0 || !names.Contains(hit[^1])), $"not the same one again: {string.Join(", ", names)}");
            anna.Client.SelectMenuItem(menus[0].Number, 2);
            match.RunUntil(() => { Read(); return menus.Count == 2; }, 1, "the list of effects");
            Check.That(menus[1].Items.Count == 9, "all effects");
            anna.Client.SelectMenuItem(menus[1].Number, effect);
            match.RunUntil(() => Find(names[0]).EffectSecondsLeft(Effect) > 0, 1, "the effect");
            hit.Add(names[0]);
        }

        Check.That(hit[0] != hit[1] && hit[1] != hit[2], string.Join(", ", hit));
        match.RunUntil(() => Find("Anna").Alive, 8, "the Watcher comes back");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void WithTwoPlayersNobodyWaitsAndOffMeansOff()
    {
        foreach ((bool on, int count) in new[] { (true, 2), (false, 3) })
        {
            using var match = new TestMatch(TestMatch.Defaults with { ModeId = "base:deathmatch", KillLimit = 0, Watcher = on });
            TestPlayer first = match.Join("Anna");
            for (int i = 1; i < count; i++)
            {
                match.Join($"Player {i}");
            }

            match.Run(0.3);
            ((IScriptWorld)match.Server).Players.First(player => player.Name == "Anna").Hurt(1000, null);
            match.Run(0.3);
            Check.That(!first.Client.Alive, "dead");
            match.RunUntil(() => first.Client.Alive, 3, "comes back as usual");
            Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
        }
    }

    /// <summary>Bots do it too. Every mode goes on, and in teams nobody annoys the own one.</summary>
    [Test]
    public static void BotsAreWatchersInEveryMode()
    {
        foreach ((string mode, string map) in new[] { ("deathmatch", "switch"), ("team_deathmatch", "switch"), ("gungame", "switch"), ("infection", "switch"), ("tactical", "switch"), ("ttt", "switch"), ("duel", "testhall"), ("waves", "switch"), ("capture_the_flag", "switch") })
        {
            var log = new List<string>();
            using GameServer server = BotTests.Start(new GameSettings { ModeId = $"base:{mode}", MapId = $"base:{map}", Bots = 8, Watcher = true, KillLimit = 0 }, log);
            IScriptWorld world = server;
            var left = new Dictionary<ushort, double>();
            var counts = new Dictionary<ushort, int>();
            int wrong = 0;
            BotTests.Run(server, 300, () =>
            {
                foreach (IScriptPlayer player in world.Players)
                {
                    double now = player.EffectSecondsLeft(Effect);
                    if (now > left.GetValueOrDefault(player.Id))
                    {
                        counts[player.Id] = counts.GetValueOrDefault(player.Id) + 1;
                        if (world.Teams == 2 && !world.Players.Any(other => !other.Alive && other.Team != player.Team))
                        {
                            wrong++;
                        }
                    }

                    left[player.Id] = now;
                }
            });
            Console.WriteLine($"        {mode}: {counts.Values.Sum()} effects on {counts.Count} bots, {world.Players.Sum(player => player.Deaths)} deaths");
            Check.That(log.Count == 0, $"{mode}: {string.Join("\n", log.Take(5))}");
            Check.That(wrong == 0, $"{mode}: {wrong} on the own team");
            if (mode is "deathmatch" or "team_deathmatch" or "gungame" or "tactical" or "capture_the_flag")
            {
                Check.That(counts.Values.Sum() >= 8 && counts.Count >= 4, $"{mode}: {counts.Values.Sum()} effects on {counts.Count}");
            }
        }
    }

    [Test]
    public static void EveryWatcherTextExists()
    {
        string folder = Path.Combine(TestMatch.ModsFolder, "base");
        string code = File.ReadAllText(Path.Combine(folder, "scripts", "watcher.lua"));
        List<string> names = [.. Regex.Matches(code, "\\{ name = \"([a-z_]+)\"").Select(match => match.Groups[1].Value)];
        Check.That(names.Count == 9, "a menu has room for nine");
        string[] others = [.. Regex.Matches(code, "\"watcher\\.([a-z_]+)[|\"]").Select(match => match.Groups[1].Value)];
        foreach (string language in new[] { "de", "en" })
        {
            string texts = File.ReadAllText(Path.Combine(folder, "loca", $"{language}.json"));
            foreach (string key in names.SelectMany(name => new[] { name, $"got_{name}", $"did_{name}" }).Concat(others).Where(key => key is not ("got_" or "did_")))
            {
                Check.That(texts.Contains($"\"watcher.{key}\""), $"{language}: {key}");
            }
        }
    }
}
