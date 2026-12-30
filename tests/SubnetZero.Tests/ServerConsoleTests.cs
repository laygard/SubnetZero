using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using SubnetZero.Core;
using SubnetZero.DedicatedServer;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Commands of the dedicated server, with a real server and real clients.</summary>
internal static class ServerConsoleTests
{
    [Test]
    public static void WrongCommandsAreExplained()
    {
        using var server = new RunningServer();
        Check.That(server.Run("") == "", "nothing");
        Check.That(server.Run("fly").Contains("'fly'"), "unknown");
        Check.That(server.Run("HELP").Contains("mods apply now|after"), "help, large letters are fine");
        Check.That(server.Run("kick").Contains("kick <name or number>"), "how to use it");
        Check.That(server.Run("kick Anna").Contains("no player 'Anna'"), "nobody there");
        Check.That(server.Run("maps") == server.Run("map") && server.Run("maps").Contains("* base:testhall"), "list of maps");
        Check.That(server.Run("map nowhere").Contains("base:arena"), "maps that exist");
        Check.That(server.Run("map arena sometimes").Contains("map <id>"), "wrong time");
        Check.That(server.Run("rule speed 5000").Contains("between 20 and 400"), "limits");
        Check.That(server.Run("rule speed fast").Contains("not a number"), "no number");
        Check.That(server.Run("rule sped 5").Contains("'rules'"), "unknown rule");
        Check.That(server.Run("weapons ban knife").Contains("cannot be banned"), "always there");
        Check.That(server.Run("mods on nothing").Contains("does not exist"), "unknown mod");
        Check.That(server.Run("mods apply now").Contains("active already"), "nothing chosen");
        Check.That(server.Run("reload").Contains("without a file"), "nothing to read");
        Check.That(server.Run("say " + new string('x', 200)).Contains("at most 80"), "too long");
        Check.That(server.Run("say hello").Contains("Nobody"), "nobody reads it");
        Check.That(server.Run("status").Contains("ms on average") && server.Run("players").Contains("Nobody"), "status");
        Check.That(!server.Stopped && server.Run("stop").Length > 0 && server.Stopped, "stop");
    }

    [Test]
    public static void PlayersAreListedToldAndKicked()
    {
        using var server = new RunningServer();
        TestGuest anna = server.Join("Anna Bell");
        TestGuest ben = server.Join("Ben");
        string list = server.Run("players");
        Check.That(list.Contains("Anna Bell") && list.Contains("127.0.0.1") && list.Contains("Ben"), list);
        Check.That(server.Run("say Grüße | 5 € {0} \u4f60\u597d") == "Sent.", "say");
        ChatMessage? message = null;
        server.PlayUntil(() => (message ??= NextChat(ben.Client)) is not null, "the line arrives");
        Check.That(message!.Text == "server.say|Grüße / 5 € {0} \u4f60\u597d", message.Text);
        Check.That(TestMatch.BaseContent.Text("de", "server.say").Contains("{0}"), "with a text for all languages");
        Check.That(server.Run("say " + new string('\u4f60', GameServer.MaxSayLength)) == "Sent.", "many bytes per letter");

        Check.That(server.Run("kick anna").StartsWith("Anna Bell"), "the beginning of a name is enough");
        server.PlayUntil(() => anna.Client.Status == ClientStatus.Disconnected, "kicked");
        Check.That(anna.Client.Reason == DisconnectReason.Kicked && ben.Client.Status == ClientStatus.Connected, "the right one, with the reason");
        Check.That(server.Run("kick #" + ben.Client.Session.PlayerId).StartsWith("Ben"), "by number");
        server.PlayUntil(() => ben.Client.Status == ClientStatus.Disconnected, "kicked");
        Check.That(server.Host.Error is null && server.Log.Any(line => line.Contains("> kick anna")), "commands are in the log");
    }

    [Test]
    public static void NamesAndNumbersAreNotMixedUp()
    {
        using var server = new RunningServer();
        TestGuest first = server.Join("Anna");
        TestGuest second = server.Join(first.Client.Session.PlayerId.ToString());
        Check.That(server.Run($"kick {first.Client.Session.PlayerId}").Contains("several"), "a name that is the number of somebody else");
        server.Run($"kick #{first.Client.Session.PlayerId}");
        server.PlayUntil(() => first.Client.Status == ClientStatus.Disconnected, "kicked");
        Check.That(second.Client.Status == ClientStatus.Connected, "# is always the number");
        server.Join("Ann");
        server.Join("Annika");
        Check.That(server.Run("kick an").Contains("several") && server.Run("kick ann").StartsWith("Ann was"), "whole names come first");
    }

    [Test]
    public static void MapsAndRulesChangeWhileTheServerIsRunning()
    {
        using var server = new RunningServer(options: ["--set", "mapRotation=base:testhall,base:arena"]);
        TestGuest anna = server.Join("Anna");
        Check.That(server.Run("rule max_health 150").Contains("150") && server.Run("rule killlimit 3").Contains("killLimit = 3"), "both kinds of rules");
        Check.That(server.Run("weapons ban sniper_heavy").Contains("base:sniper_heavy"), "short name of a weapon");
        server.Run("map power_plant after");
        server.Play(0.3);
        Check.That(anna.Client.Map.Id == "base:testhall" && anna.Client.Health == 100, "not in the middle of the match");
        server.Run("next map");
        server.PlayUntil(() => anna.Client.Map.Id == "base:power_plant" && anna.Client.Health == 150, "the chosen map with the new rules");
        Check.That(anna.Client.Match.Goal == 3 && anna.Client.BannedWeapons.Count(number => !anna.Client.Weapons[number].Reserved) == 1, "kill limit and weapon");
        server.Run("map arena");
        server.PlayUntil(() => anna.Client.Map.Id == "base:arena" && anna.Client.Alive, "at once");
        server.Run("next");
        server.PlayUntil(() => anna.Client.Map.Id == "base:testhall" && anna.Client.Alive, "rotation");
        Check.That(server.Host.Ask(host => host.Describe().MapId) == "base:testhall", "the list of servers shows the map that is played");
        Check.That(server.Run("rule max_health default").Contains("100") && server.Run("rules").Contains("killLimit"), "back to the standard");
        Check.That(server.Run("weapons allow sniper_heavy").Contains("allowed") && server.Config.Game.BannedWeapons.Count == 0, "allowed again");
        Check.That(anna.Client.Status == ClientStatus.Connected, "nobody had to join again");
    }

    [Test]
    public static void ModsAndModesChangeWhileTheServerIsRunning()
    {
        using var server = new RunningServer();
        TestGuest anna = server.Join("Anna");
        Check.That(server.Run("mods").Contains("  example_weapon"), "installed");
        Check.That(server.Run("mods on example_weapon").Contains("Not active yet") && server.Run("mods").Contains("+ example_weapon"), "chosen");
        server.Run("mods apply after");
        server.Play(0.5);
        Check.That(server.Host.ModChangePending && anna.Client.Status == ClientStatus.Connected && anna.Client.Weapons.All.Count == TestMatch.BaseContent.Weapons.All.Count, "waits for the end of the match");
        // Rules that change while waiting must not get lost with the old server.
        server.Run("rule max_health 170");
        server.Run("next map");
        server.PlayUntil(() => anna.Plays && anna.Client.Weapons.All.Count > TestMatch.BaseContent.Weapons.All.Count, "new weapon");
        server.PlayUntil(() => anna.Client.Health == 170, "rules came along");
        Check.That(!server.Host.ModChangePending && server.Run("mods").Contains("* example_weapon"), "active");

        server.Run("mode gungame after");
        server.Play(0.3);
        Check.That(server.Host.Settings.ModeId == "base:deathmatch", "not yet");
        server.Run("map arena");
        server.PlayUntil(() => anna.Plays && anna.Client.Session.ModeId == "base:gungame" && anna.Client.Map.Id == "base:arena", "mode and map together");
        server.Run("mode deathmatch after");
        server.Play(0.3);
        server.Run("next");
        server.PlayUntil(() => anna.Plays && anna.Client.Session.ModeId == "base:deathmatch", "a second time with the same mods");
        server.Run("mods off example_weapon");
        Check.That(server.Run("mods apply now").Contains("ends now"), "now");
        server.PlayUntil(() => anna.Plays && anna.Client.Weapons.All.Count == TestMatch.BaseContent.Weapons.All.Count, "without the weapon");
        Check.That(server.Host.Error is null, $"{server.Host.Error}");
    }

    [Test]
    public static void CSharpModsNeedTheirChecksum()
    {
        string built = Path.Combine(TestMatch.ModsFolder, "..", "examples", "example_streak", "bin");
        using var server = new RunningServer(options: ["--csharp-mods-folder", built]);
        server.Run("mods on example_streak");
        string checksum = ModFolders.Load(server.Config, ["example_streak"]).CSharpMods.Single().Sha256;
        string refused = server.Run("mods apply now");
        Check.That(refused.Contains(checksum) && refused.Contains("full access"), refused);
        server.Run($"mods trust {new string('a', 64)}");
        Check.That(server.Run("mods apply now").Contains(checksum) && !server.Host.ModChangePending, "another checksum does not help");
        server.Run($"mods trust {checksum.ToLowerInvariant()}");
        Check.That(server.Run("mods apply now").Contains("ends now"), "agreed");
        server.PlayUntil(() => server.Host.Ask(host => host.Content.Mods.Any(mod => mod.Id == "example_streak")), "running");
    }

    [Test]
    public static void TheFileIsReadAgain()
    {
        using var folder = new TempFolder();
        string file = folder.Write("server.json", """{ "mapId": "base:testhall", "port": 0, "respawnSeconds": 0.2 }""");
        using var server = new RunningServer(options: ["--config", file]);
        TestGuest anna = server.Join("Anna");
        folder.Write("server.json", """{ "mapId": "base:testhall", "port": 0, "rules": { "speed": "fast" } }""");
        string answer = server.Run("reload config");
        Check.That(answer.Contains("Nothing was changed") && answer.Contains("\"speed\""), answer);

        folder.Write("server.json", """{ "mapId": "base:testhall", "port": 5, "tickRate": 100, "maxHealth": 130, "password": "topsecret" }""");
        answer = server.Run("reload");
        Check.That(answer.Contains("read again") && answer.Contains("tickRate, port"), answer);
        server.Run("next");
        server.PlayUntil(() => anna.Client.Health == 130, "new rules");
        Check.That(server.Host.Settings is { TickRate: 64, Password: "topsecret" }, "speed as before, new password");

        folder.Write("server.json", """{ "mapId": "base:testhall", "modeId": "base:gungame", "mods": ["example_weapon"] }""");
        Check.That(server.Run("reload").Contains("after this match"), "other content needs a new match");
        server.Run("next");
        server.PlayUntil(() => server.Host.Settings.ModeId == "base:gungame", "new mode");
        Check.That(!server.Log.Any(line => line.Contains("topsecret")), "no password in the log");
    }

    [Test]
    public static void TheWatcherReportsWhoComesAndGoes()
    {
        using var server = new RunningServer();
        var watcher = new ServerWatcher(server.Host, server.LogFile);
        watcher.Look();
        TestGuest anna = server.Join("Anna");
        watcher.Look();
        watcher.Look();
        Check.That(server.Log.Count(line => line.Contains("Anna joined from 127.0.0.1")) == 1, string.Join("\n", server.Log));
        Check.That(server.Log.Count(line => line.Contains("Map base:testhall")) == 1, "the map once");
        server.Run("kick Anna");
        watcher.Look();
        Check.That(server.Log.Count(line => line.Contains("Anna left")) == 1, "left");
    }

    [Test]
    public static void QuestionsNeverBlockForEver()
    {
        var server = new RunningServer();
        Check.That(server.Host.Ask(host => host.MapId) == "base:testhall", "an answer");
        try
        {
            server.Host.Ask<int>(_ => throw new InvalidOperationException("mine"));
            throw new TestFailedException("the error should come back");
        }
        catch (InvalidOperationException exception)
        {
            Check.That(exception.Message == "mine" && server.Host.Error is null, "errors belong to whoever asked");
        }

        server.Dispose();
        Check.That(server.Run("status").Contains("did not work"), "the server is gone");
    }

    [Test]
    public static void TheRealProgramReadsCommandsAndEndsProperly()
    {
        using var folder = new TempFolder();
        string program = Path.Combine(AppContext.BaseDirectory, "subnetzero-server.dll");
        string file = Path.Combine(folder.Path, "own.json");
        Check.That(Start([program, "--init", file], "").Code == 0 && Start([program, "--init", file], "").Code == 2, "writes the file once");
        (int code, string output) = Start([program, "--config", file, "--port", "0", "--password", "topsecret", "--log", Path.Combine(folder.Path, "server.log")], "status\nfly\nstop\n");
        Check.That(code == 0 && output.Contains("ms on average") && output.Contains("'fly'") && output.Contains("Stopped."), $"{code}: {output}");
        string log = File.ReadAllText(Path.Combine(folder.Path, "server.log"));
        Check.That(log.Contains("> stop") && log.Contains("Stopped.") && !log.Contains("topsecret"), log);
        (code, output) = Start([program, "--port", "0", "--seconds", "1.5"], "");
        Check.That(code == 0 && output.Contains("tick"), $"goes on without input: {output}");
        File.WriteAllText(file, "{ \"bots\": 1000 }");
        (code, output) = Start([program, "--config", file], "");
        Check.That(code == 2 && output.Contains("own.json, line 1: \"bots\" is 1000, allowed is 0 to 16"), output);
    }

    private static (int Code, string Output) Start(string[] arguments, string input)
    {
        using Process process = Process.Start(new ProcessStartInfo("dotnet", arguments) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true })!;
        process.StandardInput.Write(input);
        process.StandardInput.Close();
        System.Threading.Tasks.Task<string> errors = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd() + errors.Result;
        process.WaitForExit();
        return (process.ExitCode, output);
    }

    private static ChatMessage? NextChat(GameClient client)
    {
        while (client.TryGetMessage(out ServerMessage? message))
        {
            if (message is ChatMessage chat)
            {
                return chat;
            }
        }

        return null;
    }

    /// <summary>A server like the one of the program, only without console, plus its players.</summary>
    private sealed class RunningServer : IDisposable
    {
        public readonly ServerHost Host;
        public readonly List<string> Log = [];
        public readonly ServerLog LogFile;
        public bool Stopped;
        private readonly AdminConsole m_Console;
        private readonly TempFolder m_Cache = new();
        private readonly List<TestGuest> m_Guests = [];

        public RunningServer(string[]? options = null)
        {
            options ??= [];
            StartOptions start = StartOptions.Parse(options.Contains("--config") ? options : ["--map", "base:testhall", "--port", "0", .. options]);
            (ServerConfig config, ModContent content, _) = start.Load();
            LogFile = new ServerLog(line =>
            {
                lock (Log)
                {
                    Log.Add(line);
                }
            });
            Host = ServerHost.Start(config.Game, content, config.Port, LogFile.Write);
            m_Console = new AdminConsole(Host, config, content, start, LogFile, () => Stopped = true);
        }

        public ServerConfig Config => m_Console.Config;

        public string Run(string command)
        {
            var answer = new List<string>();
            m_Console.Execute(command, answer.Add);
            return string.Join("\n", answer);
        }

        public TestGuest Join(string name)
        {
            var guest = new TestGuest(() => new GameClient(new IPEndPoint(IPAddress.Loopback, Host.Port), name, "", new ModCache(m_Cache.Path, TestMatch.BaseContent)));
            m_Guests.Add(guest);
            PlayUntil(() => guest.Plays, $"{name} plays");
            return guest;
        }

        public void Play(double seconds)
        {
            long started = Environment.TickCount64;
            PlayUntil(() => Environment.TickCount64 - started >= seconds * 1000, "time passes");
        }

        public void PlayUntil(Func<bool> condition, string what)
        {
            long started = Environment.TickCount64;
            while (!condition())
            {
                Check.That(Environment.TickCount64 - started < 20000 && Host.Error is null, $"{what}: {Host.Error?.ToString() ?? "timed out"}");
                m_Guests.ForEach(guest => guest.Update());

                Thread.Sleep(10);
            }
        }

        public void Dispose()
        {
            m_Guests.ForEach(guest => guest.Client.Dispose());
            Host.Dispose();
            m_Cache.Dispose();
        }
    }

    /// <summary>A player who joins again by itself when the server changes its mods, like the game does.</summary>
    private sealed class TestGuest(Func<GameClient> connect)
    {
        public GameClient Client { get; private set; } = connect();

        public bool Plays => Client.Status == ClientStatus.Connected && Client.Alive;

        public void Update()
        {
            if (Client is { Status: ClientStatus.Disconnected, Reason: DisconnectReason.ModsChanged })
            {
                Client.Dispose();
                Client = connect();
            }

            Client.Poll();
            Client.Tick(InputButtons.None, 0, 0, 1);
        }
    }
}
