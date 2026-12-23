using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Libraries are never transferred and never run without the agreement of the user. And: changing mods while players are there.</summary>
internal static class CSharpModTests
{
    private const string Id = "example_streak";

    private static string BuiltMod
    {
        get
        {
            for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
            {
                string mod = Path.Combine(folder.FullName, "examples", Id, "bin", Id);
                if (File.Exists(Path.Combine(mod, $"{Id}.dll")))
                {
                    return mod;
                }
            }

            throw new TestFailedException("the example in C# was not built");
        }
    }

    [Test]
    public static void NothingRunsWithoutAgreement()
    {
        using var folder = new CodeFolder();
        ModContent content = folder.Load(Id);
        CSharpMod library = content.CSharpMods.Single();
        Check.That(library is { ModId: Id, Side: CSharpSide.Server, Sha256.Length: 64 }, "described");
        Check.That(Fails(() => ServerHost.Start(TestMatch.Defaults, content, 0).Dispose()).Contains("agreed"), "not without agreement");
        Check.That(Fails(() => ServerHost.Start(TestMatch.Defaults, content, 0, trustedLibraries: [new string('A', 64)]).Dispose()).Contains("agreed"), "agreement to another file does not count");
        ServerHost.Start(TestMatch.Defaults, content, 0, trustedLibraries: [library.Sha256]).Dispose();

        // One changed byte is another file.
        byte[] bytes = File.ReadAllBytes(library.Path);
        bytes[^1] ^= 1;
        File.WriteAllBytes(library.Path, bytes);
        Check.That(Fails(() => ServerHost.Start(TestMatch.Defaults, content, 0, trustedLibraries: [library.Sha256]).Dispose()).Contains("changed"), "changed after loading");
        Check.That(folder.Load(Id).CSharpMods.Single().Sha256 != library.Sha256, "new checksum, new question");
    }

    [Test]
    public static void LibrariesOnlyCountInTheirOwnFolder()
    {
        using var folder = new CodeFolder();
        Check.That(Fails(() => ModContent.LoadFolders([TestMatch.ModsFolder, folder.Path], [Id])).Contains("csharp_mods"), "not from the normal folder");
    }

    [Test]
    public static void ServerModsWorkWithoutInstallationForThePlayers()
    {
        using var folder = new CodeFolder();
        ModContent content = folder.Load(Id);
        Check.That(content.TransferableFiles().Any(entry => entry.Mod == Id) && content.TransferableFiles().All(entry => !entry.File.Path.EndsWith(".dll", StringComparison.Ordinal)), "texts are sent, the library is not");
        var log = new List<string>();
        string cache = Directory.CreateTempSubdirectory("subnetzero-cache-").FullName;
        using ServerHost host = ServerHost.Start(TestMatch.Defaults with { Bots = 6, BotsFillUp = false, KillLimit = 0 }, content, 0, log.Add, [content.CSharpMods[0].Sha256]);
        using GameClient client = Connect(host, new ModCache(cache, TestMatch.BaseContent), "A");
        var seen = new List<string>();
        Play([client], () =>
        {
            while (client.Status == ClientStatus.Connected && client.TryGetMessage(out ServerMessage? message))
            {
                seen.Add((message as ChatMessage)?.Text ?? "");
            }

            return seen.Any(text => text.StartsWith("streak.running|", StringComparison.Ordinal));
        }, 90);
        Check.That(log.Any(line => line.Contains("ready")), "the mod has started");
        Check.That(client.Content.Text("de", "streak.running").Contains("Serie"), "its texts have arrived");
        Check.That(Directory.GetFiles(cache, "*", SearchOption.AllDirectories).All(file => !IsLibrary(file)), "no library in the cache");
    }

    [Test]
    public static void ModsForBothSidesNameWhatIsMissing()
    {
        using var folder = new CodeFolder();
        folder.Rewrite("both");
        ModContent content = folder.Load(Id);
        CSharpMod library = content.CSharpMods.Single();
        using ServerHost host = ServerHost.Start(TestMatch.Defaults, content, 0, trustedLibraries: [library.Sha256]);
        string cache = Directory.CreateTempSubdirectory("subnetzero-cache-").FullName;
        using GameClient without = Connect(host, new ModCache(cache, TestMatch.BaseContent), "A");
        Play([without], () => without.Status == ClientStatus.Disconnected, 20);
        Check.That(without.Reason == DisconnectReason.LibraryMissing && without.MissingLibrary is { ModId: Id, Version: "1.0.0" } missing && missing.Sha256 == library.Sha256, $"{without.Reason}, {without.MissingLibrary?.Message}");
        Check.That(without.Progress.Received == 0, "nothing was loaded before");
        var ready = new ModCache(cache, TestMatch.BaseContent) { Libraries = new Dictionary<string, CSharpMod> { [library.Sha256] = library } };
        using GameClient with = Connect(host, ready, "B");
        Play([with], () => with.Status == ClientStatus.Connected, 20);
        Check.That(with.Libraries.Single().Sha256 == library.Sha256, "the game knows what to start");
    }

    [Test]
    public static void ErrorsInALibraryDoNotStopTheGame()
    {
        var world = new FakeWorld("base:deathmatch");
        var scripts = new ScriptHost(world, []);
        int calls = 0;
        scripts.Add("broken", new Broken(() => calls++));
        for (int i = 0; i < 40; i++)
        {
            scripts.Raise("MatchStart");
        }

        Check.That(calls == 20 && scripts.Disabled.Contains("broken"), $"switched off after 20 errors, {calls} calls");
        double? damage = null;
        scripts.Add("half", new Halver());
        damage = scripts.RaiseChangeable("PlayerDamage", [("damage", 40), ("weapon", null)], "damage");
        Check.That(damage == 20, $"changes numbers like Lua, {damage}");
        Check.That(scripts.RaiseChangeable("PlayerDamage", [("damage", 1000), ("weapon", null)], "damage") is null, "and can cancel");
    }

    [Test]
    public static void NewModsReachEverybodyBetweenTwoMatches()
    {
        using var mods = new TestMods();
        mods.Add("first", ("assets/a.txt", "one")).AddLarge("second", 3);
        string folder = Directory.CreateTempSubdirectory("subnetzero-cache-").FullName;
        using ServerHost host = ServerHost.Start(TestMatch.Defaults with { TimeLimitSeconds = 3, ResultSeconds = 1, KillLimit = 0 }, mods.Load("first"), 0);
        int port = host.Port;
        List<GameClient> clients = Enumerable.Range(0, 3).Select(i => Connect(host, new ModCache($"{folder}/{i}", TestMatch.BaseContent), $"P{i}")).ToList();
        Play(clients, () => clients.All(client => client.Status == ClientStatus.Connected), 20);
        ModContent content = mods.Load("first", "second");
        host.ChangeMods(content, TestMatch.Defaults with { KillLimit = 0 });
        Play(clients, () => clients.All(client => client.Status == ClientStatus.Disconnected), 20);
        Check.That(clients.All(client => client.Reason == DisconnectReason.ModsChanged), string.Join(", ", clients.Select(client => client.Reason)));

        // Two come back, the third one takes too long. The game waits, but not forever.
        clients.ForEach(client => client.Dispose());
        clients = Enumerable.Range(0, 3).Select(i => Connect(host, new ModCache($"{folder}/{i}", TestMatch.BaseContent), $"P{i}")).ToList();
        Check.That(host.Port == port, "same address");
        Play(clients.Take(2).ToList(), () => clients.Take(2).All(client => client.Status == ClientStatus.Connected), 20);
        Play(clients.Take(2).ToList(), Wait(1), 5);
        Check.That(clients.Take(2).All(client => !client.Alive && client.Phase == "loading"), "waits for the third one");
        Play(clients, () => clients.All(client => client.Alive), 20);
        Check.That(clients.All(client => client.Content.Hash == content.Hash), "everybody has the new mods");
        clients.ForEach(client => client.Dispose());
    }

    [Test]
    public static void TheGameStartsWithoutThoseWhoTakeTooLong()
    {
        using var mods = new TestMods();
        mods.Add("first", ("assets/a.txt", "one"));
        GameSettings settings = TestMatch.Defaults with { ModWaitSeconds = 2 };
        using ServerHost host = ServerHost.Start(settings, TestMatch.BaseContent, 0);
        var cache = new ModCache(Directory.CreateTempSubdirectory("subnetzero-cache-").FullName, TestMatch.BaseContent);
        using GameClient a = Connect(host, cache, "A"), b = Connect(host, cache, "B");
        Play([a, b], () => a.Alive && b.Alive, 20);
        host.ChangeMods(mods.Load("first"), settings, now: true);
        Play([a, b], () => a.Status == ClientStatus.Disconnected, 10);
        using GameClient again = Connect(host, cache, "A");
        long started = Stopwatch.GetTimestamp();
        Play([again], () => again.Status == ClientStatus.Connected && again.Alive, 15);
        Check.That(Stopwatch.GetElapsedTime(started).TotalSeconds < 6, "two seconds of patience");
    }

    private static Func<bool> Wait(double seconds)
    {
        long started = Stopwatch.GetTimestamp();
        return () => Stopwatch.GetElapsedTime(started).TotalSeconds > seconds;
    }

    private static bool IsLibrary(string file)
    {
        using FileStream stream = File.OpenRead(file);
        return stream.ReadByte() == 'M' && stream.ReadByte() == 'Z';
    }

    private static string Fails(Action action)
    {
        try
        {
            action();
        }
        catch (ModException exception)
        {
            return exception.Message;
        }

        throw new TestFailedException("should have been refused");
    }

    private static GameClient Connect(ServerHost host, ModCache cache, string name) => new(new IPEndPoint(IPAddress.Loopback, host.Port), name, "", cache);

    private static void Play(List<GameClient> clients, Func<bool> done, double timeoutSeconds)
    {
        long started = Stopwatch.GetTimestamp();
        while (!done())
        {
            Check.That(Stopwatch.GetElapsedTime(started).TotalSeconds < timeoutSeconds, "timed out: " + string.Join("; ", clients.Select(client => $"{client.Status} {client.Reason} {client.ReasonDetails}")));
            foreach (GameClient client in clients)
            {
                client.Poll();
                client.Tick(InputButtons.None, 0, 0, 1);
            }

            Thread.Sleep(5);
        }
    }

    private sealed class Broken(Action called) : IServerMod
    {
        public void Start(IServerModContext game) => game.On("MatchStart", _ =>
        {
            called();
            throw new InvalidOperationException("on purpose");
        });
    }

    private sealed class Halver : IServerMod
    {
        public void Start(IServerModContext game) => game.On("PlayerDamage", happened =>
        {
            happened.Cancel = happened.Number > 500;
            happened.Number /= 2;
        });
    }

    /// <summary>A copy of the built example in a folder of its own.</summary>
    private sealed class CodeFolder : IDisposable
    {
        public CodeFolder()
        {
            foreach (string file in Directory.GetFiles(BuiltMod, "*", SearchOption.AllDirectories))
            {
                string target = System.IO.Path.Combine(Path, Id, System.IO.Path.GetRelativePath(BuiltMod, file));
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }
        }

        public string Path { get; } = Directory.CreateTempSubdirectory("subnetzero-code-").FullName;

        public ModContent Load(string id) => ModContent.LoadFolders([TestMatch.ModsFolder], [id], [Path]);

        public void Rewrite(string side) => File.WriteAllText(System.IO.Path.Combine(Path, Id, "mod.json"), JsonSerializer.Serialize(new
        {
            id = Id, version = "1.0.0", apiVersion = "1", nameKey = "mod.example_streak.name", dependencies = new[] { "base" }, csharp = new { file = $"{Id}.dll", runs = side },
        }));

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
