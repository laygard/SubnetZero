using System;
using System.IO;
using System.Linq;
using System.Text;
using SubnetZero.Core;
using SubnetZero.DedicatedServer;

namespace SubnetZero.Tests;

/// <summary>File, command line and log of the dedicated server.</summary>
internal static class ServerConfigTests
{
    [Test]
    public static void TheExampleContainsEverySettingWithItsStandard()
    {
        string text = ExampleConfig.Create(TestMatch.BaseContent);
        foreach (var property in ConfigReader.ServerProperties.Concat(RuleBook.GameProperties))
        {
            Check.That(text.Contains($"  \"{ConfigReader.NameOf(property)}\": "), $"{property.Name} is missing in the example");
        }

        ConfigReader reader = Read(text);
        Check.That(reader.Problems.Count == 0 && reader.Warnings.Count == 0, string.Join("\n", reader.Problems.Concat(reader.Warnings)));
        var standard = new GameSettings();
        foreach (var property in RuleBook.GameProperties.Where(RuleBook.IsNumber))
        {
            Check.That(RuleBook.Number(property, reader.Config.Game) == RuleBook.Number(property, standard), property.Name);
        }

        Check.That(reader.Config.Game.Movement == standard.Movement && reader.Config.Port == new ServerConfig().Port, "the rest is standard, too");
        Check.That(text.Contains("win_rounds") && text.Contains("base:sniper_heavy") && text.Contains("base:power_plant"), "lists of what is possible");
    }

    [Test]
    public static void SettingsComeFromTheFileAndTheCommandLineWins()
    {
        using var folder = new TempFolder();
        Directory.CreateDirectory(Path.Combine(folder.Path, "more"));
        string file = folder.Write("server.json", """
            {
              // Comments and a comma at the end are allowed.
              "serverName": "Küche", "maxPlayers": 40, "bots": 3, "botsFillUp": false, "respawnSeconds": 2.5, "port": 5000,
              "mapRotation": ["base:arena", "base:power_plant"], "rules": { "speed": 120, "friendly_fire": true },
              "movement": { "airAcceleration": 20 }, "logFile": "logs/server.log", "modsFolders": ["more"],
            }
            """);
        ServerConfig config = StartOptions.Parse(["--config", file, "--bots", "7", "--map", "base:testhall", "--set", "killLimit=5", "--rule", "gravity=50", "--set", "bannedWeapons=base:sniper_heavy, base:mg_light", "--set", "randomMapOrder=on"]).Load().Config;
        GameSettings game = config.Game;
        Check.That(game is { ServerName: "Küche", MaxPlayers: 40, BotsFillUp: false, RespawnSeconds: 2.5f, MapRotation.Count: 2 } && config.Port == 5000, "from the file");
        Check.That(game is { Bots: 7, MapId: "base:testhall", KillLimit: 5, RandomMapOrder: true, BannedWeapons: ["base:sniper_heavy", "base:mg_light"] }, "from the command line");
        Check.That(game.Rules["speed"] == 120 && game.Rules["friendly_fire"] == 1 && game.Rules["gravity"] == 50, "rules from both");
        Check.That(game.Movement is { AirAcceleration: 20, RunSpeed: 5.5f }, "only one value of a group");
        Check.That(config.LogFile == Path.Combine(folder.Path, "logs", "server.log") && config.ModsFolders[0] == Path.Combine(folder.Path, "more"), "paths belong to the file");
    }

    [Test]
    public static void EveryWrongValueIsNamedWithPlaceAndReason()
    {
        ConfigReader reader = Read("""
            {
              "serverNme": "x",
              "maxPlayers": 70000,
              "bots": "five",
              "password": 987654,
              "friendlyFire": 1,
              "port": 1, "port": 2,
              "mapId": "base:arna",
              "mapRotation": "base:arena",
              "movement": { "runSpeed": -4 },
              "trustedMods": ["abc"],
              "modsFolders": ["nowhere"],
              "serverName": "",
              "rules": {
                "speed": 9999,
                "sped": 5
              }
            }
            """);
        string[] expected =
        [
            "test.json, line 2: \"serverNme\" is not a setting. Do you mean \"serverName\"",
            "line 3: \"maxPlayers\" is 70000, allowed is 2 to 65535",
            "line 4: \"bots\" has to be a number, but is \"five\"",
            "line 5: \"password\" has to be a text",
            "line 6: \"friendlyFire\" has to be true or false, but is 1",
            "line 7: \"port\" is there twice",
            "line 8: \"mapId\" 'base:arna' does not exist. Available: base:arena",
            "line 9: \"mapRotation\" has to be a list",
            "line 10: \"movement\" contains \"runSpeed\", which is -4",
            "line 11: \"trustedMods\" contains 'abc'",
            "line 12: \"modsFolders\" contains the folder",
            "line 13: \"serverName\" needs 1 to 32 characters",
            "line 15: \"rules.speed\" is 9999, allowed is 20 to 400",
            "line 16: \"rules.sped\" 'sped' does not exist",
        ];
        foreach (string text in expected)
        {
            Check.That(reader.Problems.Any(problem => problem.Contains(text, StringComparison.Ordinal)), $"missing: {text}\n{string.Join("\n", reader.Problems)}");
        }

        Check.That(reader.Problems.Count == expected.Length, string.Join("\n", reader.Problems));
        Check.That(!reader.Problems.Any(problem => problem.Contains("987654")), "never shows the password");
        Check.That(Fails(() => Read("{\n \"bots\": 5\n \"port\": 1 }")).Contains("line 3"), "place of a missing comma");
        Check.That(Fails(() => Read("""{ "modsFolders": ["C:\mods"] }""")).Contains("write / or"), "typical mistake with paths");
        Check.That(Fails(() => Read("[]")).Contains("between"), "not a list");
    }

    [Test]
    public static void SameRuleUnderTwoNamesIsReported()
    {
        ConfigReader reader = Read("""{ "maxHealth": 120, "rules": { "max_health": 150, "win_rounds": 5 } }""");
        Check.That(reader.Problems.Count == 0 && reader.Warnings.Count == 2, string.Join("\n", reader.Problems.Concat(reader.Warnings)));
        RuleValue health = RuleBook.List(reader.Config.Game, TestMatch.BaseContent.Modes["base:deathmatch"]).Single(rule => rule.Name == "max_health");
        Check.That(health is { Value: 150, Default: 100, Min: 1 }, "the rule wins");
        Check.That(RuleBook.RuleOfProperty.Count == 22, $"all twins are found, {string.Join(", ", RuleBook.RuleOfProperty.Keys)}");
    }

    [Test]
    public static void OptionsAreChecked()
    {
        Check.That(Fails(() => StartOptions.Parse(["--prt", "5"])).Contains("--prt"), "unknown");
        Check.That(Fails(() => StartOptions.Parse(["--port"])).Contains("missing"), "no value");
        Check.That(Fails(() => StartOptions.Parse(["--set", "bots"])).Contains("name=value"), "no equals sign");
        Check.That(Fails(() => StartOptions.Parse(["--bots", "many"]).Load()).Contains("command line: \"bots\""), "wrong value");
        Check.That(Fails(() => StartOptions.Parse(["--config", "nowhere.json"]).Load()).Contains("--init nowhere.json"), "missing file");
        Check.That(StartOptions.Parse(["--init"]).Init == "server.json" && StartOptions.Parse(["--init", "a.json"]).Init == "a.json", "example");
        Check.That(StartOptions.Parse(["--password", ""]).Load().Config.Game.Password == "", "an empty password is one");
    }

    [Test]
    public static void TheLogFileStaysSmall()
    {
        using var folder = new TempFolder();
        string path = Path.Combine(folder.Path, "logs", "server.log");
        var console = new StringBuilder();
        using (var log = new ServerLog(line => console.AppendLine(line), path, maxBytes: 1000, files: 3))
        {
            for (int i = 0; i < 200; i++)
            {
                log.Write($"line {i}");
            }
        }

        string[] files = Directory.GetFiles(Path.GetDirectoryName(path)!).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray()!;
        Check.That(files.SequenceEqual(["server.1.log", "server.2.log", "server.log"]), string.Join(", ", files));
        Check.That(files.All(file => new FileInfo(Path.Combine(folder.Path, "logs", file)).Length <= 1000), "no file is too large");
        Check.That(File.ReadAllText(path).TrimEnd().EndsWith("line 199", StringComparison.Ordinal), "newest line in the first file");
        Check.That(console.ToString().Contains("line 0"), "the console gets everything");
        using (var log = new ServerLog(_ => { }, path, maxBytes: 1000, files: 3))
        {
            log.Write("again");
        }

        Check.That(File.ReadAllLines(path).Length > 1, "goes on in the same file after a restart");
    }

    public static ConfigReader Read(string json)
    {
        var reader = new ConfigReader();
        reader.Read(json, "test.json", Path.GetTempPath());
        reader.CheckValues();
        reader.CheckContent(TestMatch.BaseContent);
        return reader;
    }

    private static string Fails(Action action)
    {
        try
        {
            action();
        }
        catch (ConfigException exception)
        {
            return exception.Message;
        }

        throw new TestFailedException("should have failed");
    }
}

internal sealed class TempFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("subnetzero-server-").FullName;

    public string Write(string name, string text)
    {
        string file = System.IO.Path.Combine(Path, name);
        File.WriteAllText(file, text);
        return file;
    }

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
