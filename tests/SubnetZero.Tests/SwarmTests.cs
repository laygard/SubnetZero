using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Players pass mods on to each other. Whatever goes wrong there, the host helps out.</summary>
internal static class SwarmTests
{
    private const long Megabyte = 1 << 20;

    [Test]
    public static void ManyPlayersLoadALargeModAndTheHostSendsItAboutOnce() => Check.That(Measure(8, 48), "see above");

    /// <summary>Acceptance of phase 8: everybody has the mod, the host has sent at most twice its size.</summary>
    public static bool Measure(int players, int megabytes)
    {
        using var mods = new TestMods();
        ModContent content = mods.AddLarge("large", megabytes).Load("large");
        using var folders = new Folders();
        using ServerHost host = ServerHost.Start(TestMatch.Defaults with { ModMegabytesPerSecond = 0 }, content, 0);
        long started = Stopwatch.GetTimestamp();
        List<GameClient> clients = Enumerable.Range(0, players).Select(i => Connect(host, folders.NewCache(), $"P{i}")).ToList();
        try
        {
            Play(clients, () => clients.All(client => client.Status == ClientStatus.Connected), 240);
            double seconds = Stopwatch.GetElapsedTime(started).TotalSeconds;
            double share = host.ModBytesSent / (double)(megabytes * Megabyte);
            Console.WriteLine($"        {players} players, {megabytes} MB each in {seconds:F1} s: the host sent {share:F2} times the size, players {clients.Sum(client => client.Exchange.PassedOn) / Megabyte} MB");
            foreach (GameClient client in clients)
            {
                Check.That(client.Content.Hash == content.Hash, "complete");
            }

            return share <= 2;
        }
        finally
        {
            clients.ForEach(client => client.Dispose());
        }
    }

    [Test]
    public static void DamagedBlocksAreNoticedAndFetchedAgain()
    {
        using var mods = new TestMods();
        ModContent content = mods.AddLarge("large", 12).Load("large");
        using var folders = new Folders();
        using ServerHost host = ServerHost.Start(TestMatch.Defaults, content, 0);
        using GameClient liar = Connect(host, folders.NewCache(), "Liar", share: false);
        Play([liar], () => liar.Status == ClientStatus.Connected, 60);
        // Says it has everything, but sends garbage of the right length.
        using var rogue = new RogueSender(host, liar.Session.Token, content, answers: true);
        using GameClient victim = Connect(host, folders.NewCache(), "Victim");
        Play([victim], () => victim.Status == ClientStatus.Connected, 60);
        Check.That(rogue.Requests > 0, "the rogue was asked");
        Check.That(File.ReadAllBytes(victim.Content.Locate("large:assets/large.ogg")).AsSpan().SequenceEqual(File.ReadAllBytes(content.Locate("large:assets/large.ogg"))), "the content is right anyway");
        Check.That(rogue.Requests <= 8, $"asked again and again: {rogue.Requests}");
    }

    [Test]
    public static void PlayersWhoCannotBeReachedDoNotStopAnybody()
    {
        using var mods = new TestMods();
        ModContent content = mods.AddLarge("large", 12).Load("large");
        using var folders = new Folders();
        using ServerHost host = ServerHost.Start(TestMatch.Defaults, content, 0);
        using GameClient first = Connect(host, folders.NewCache(), "First", share: false);
        Play([first], () => first.Status == ClientStatus.Connected, 60);
        using var silent = new RogueSender(host, first.Session.Token, content, answers: false);
        using GameClient second = Connect(host, folders.NewCache(), "Second");
        long started = Stopwatch.GetTimestamp();
        Play([second], () => second.Status == ClientStatus.Connected, 60);
        Check.That(second.Exchange.FromPlayers == 0, "everything came from the host");
        Check.That(Stopwatch.GetElapsedTime(started).TotalSeconds < 20, "in reasonable time");
    }

    [Test]
    public static void InterruptedTransfersContinue()
    {
        using var mods = new TestMods();
        ModContent content = mods.AddLarge("large", 24).Load("large");
        using var folders = new Folders();
        string folder = folders.New();
        using ServerHost host = ServerHost.Start(TestMatch.Defaults with { ModMegabytesPerSecond = 12 }, content, 0);
        long before;
        using (GameClient client = Connect(host, new ModCache(folder, TestMatch.BaseContent), "A"))
        {
            Play([client], () => client.Progress.Received > 9 * Megabyte, 30);
            before = client.Progress.Received;
        }

        Thread.Sleep(300);
        using GameClient again = Connect(host, new ModCache(folder, TestMatch.BaseContent), "A");
        Play([again], () => again.Status == ClientStatus.Connected, 60);
        long rest = again.Progress.Received;
        Check.That(rest < (24 * Megabyte) - before + (6 * Megabyte) && rest > 0, $"first {before / Megabyte} MB, then {rest / Megabyte} MB");
        again.Dispose();
        using GameClient third = Connect(host, new ModCache(folder, TestMatch.BaseContent), "A");
        Play([third], () => third.Status == ClientStatus.Connected, 60);
        Check.That(third.Progress.Received == 0, "nothing the second time");
        Check.That(Directory.GetFiles(folder, "*.part", SearchOption.AllDirectories).Length == 0, "nothing is left lying around");
    }

    [Test]
    public static void OldFilesLeaveTheCacheWhenItIsFull()
    {
        using var folders = new Folders();
        string folder = folders.New();
        using var mods = new TestMods();
        mods.AddLarge("old", 6, 1).AddLarge("new", 6, 2);
        foreach (string id in new[] { "old", "new" })
        {
            ModContent content = mods.Load(id);
            using ServerHost host = ServerHost.Start(TestMatch.Defaults, content, 0);
            var cache = new ModCache(folder, TestMatch.BaseContent) { MaxMegabytes = 8 };
            using GameClient client = Connect(host, cache, "A");
            Play([client], () => client.Status == ClientStatus.Connected, 60);
            Check.That(cache.SizeInBytes is > 6 * Megabyte and < 7 * Megabyte, $"{id}: {cache.SizeInBytes / Megabyte} MB");
            ulong hash = TransferMod.ShortHash(id, content.TransferableFiles().Where(entry => entry.Mod == id).Select(entry => entry.File));
            Check.That(cache.HasMod(hash), "the server list knows that nothing is missing");
            Thread.Sleep(50);
        }

        ModContent first = mods.Load("old");
        Check.That(!new ModCache(folder, TestMatch.BaseContent).HasMod(TransferMod.ShortHash("old", first.TransferableFiles().Where(entry => entry.Mod == "old").Select(entry => entry.File))), "the old one has to be loaded again");
    }

    [Test]
    public static void TooLargeModsAreRefusedWithTheirName()
    {
        using var mods = new TestMods();
        ModContent content = mods.AddLarge("large", 5).Load("large");
        using var folders = new Folders();
        using ServerHost host = ServerHost.Start(TestMatch.Defaults, content, 0);
        using GameClient client = Connect(host, new ModCache(folders.New(), TestMatch.BaseContent) { MaxDownloadMegabytes = 3 }, "A");
        Play([client], () => client.Status == ClientStatus.Disconnected, 20);
        Check.That(client.Reason == DisconnectReason.BadMods && client.ReasonDetails.Contains("large"), $"{client.Reason}: {client.ReasonDetails}");
    }

    [Test]
    public static void PlayersOnlyGiveBlocksOfThisServerToItsPlayers()
    {
        using var folder = new Folders();
        string secret = Path.Combine(folder.New(), "secret.txt");
        File.WriteAllText(secret, "private");
        using var server = new BlockServer(0, key => key == 77, hash => hash == new string('A', 64) ? new BlockLocation(secret, 0, 7) : null, new RateLimiter(0));
        long? Ask(ulong key, string hash)
        {
            using var client = new TcpClient();
            client.Connect(IPAddress.Loopback, server.Port);
            client.ReceiveTimeout = 2000;
            client.GetStream().Write(TransferProtocol.CreateRequest(key, hash));
            byte[] answer = new byte[8];
            try
            {
                return client.GetStream().ReadAtLeast(answer, 8, throwOnEndOfStream: false) == 8 ? BitConverter.ToInt64(answer) : null;
            }
            catch (IOException)
            {
                return null;
            }
        }

        Check.That(Ask(77, new string('A', 64)) == 7, "a known block for a participant");
        Check.That(Ask(78, new string('A', 64)) is null, "nothing for strangers");
        Check.That(Ask(77, new string('B', 64)) == -1 && Ask(77, TransferProtocol.ListRequest) == -1, "nothing else");
    }

    [Test]
    public static void TheLimitForTheHostHolds()
    {
        using var mods = new TestMods();
        ModContent content = mods.AddLarge("large", 12).Load("large");
        using var folders = new Folders();
        using ServerHost host = ServerHost.Start(TestMatch.Defaults with { ModMegabytesPerSecond = 6 }, content, 0);
        long started = Stopwatch.GetTimestamp();
        using GameClient client = Connect(host, folders.NewCache(), "A");
        Play([client], () => client.Status == ClientStatus.Connected, 60);
        double seconds = Stopwatch.GetElapsedTime(started).TotalSeconds;
        Check.That(seconds is > 1.7 and < 6, $"12 MB with 6 MB/s took {seconds:F1} s");
    }

    private static GameClient Connect(ServerHost host, ModCache cache, string name, bool share = true) =>
        new(new IPEndPoint(IPAddress.Loopback, host.Port), name, "", cache, transfer: new TransferOptions(share));

    private static void Play(List<GameClient> clients, Func<bool> done, double timeoutSeconds)
    {
        long started = Stopwatch.GetTimestamp();
        while (!done())
        {
            Check.That(Stopwatch.GetElapsedTime(started).TotalSeconds < timeoutSeconds, "timed out: " + string.Join("; ", clients.Select(client => $"{client.Status} {client.Reason} {client.ReasonDetails} {client.Progress}")));
            foreach (GameClient client in clients)
            {
                client.Poll();
                client.Tick(InputButtons.None, 0, 0, 1);
            }

            Thread.Sleep(5);
        }
    }

    private sealed class Folders : IDisposable
    {
        private readonly List<string> m_All = [];

        public string New()
        {
            m_All.Add(Directory.CreateTempSubdirectory("subnetzero-cache-").FullName);
            return m_All[^1];
        }

        public ModCache NewCache() => new(New(), TestMatch.BaseContent);

        public void Dispose()
        {
            foreach (string folder in m_All)
            {
                try
                {
                    Directory.Delete(folder, recursive: true);
                }
                catch (IOException)
                {
                    // A transfer that was just stopped may still hold a file for a moment on Windows.
                }
            }
        }
    }

    /// <summary>Joins the exchange with the token of a real player and claims to have every block.</summary>
    private sealed class RogueSender : IDisposable
    {
        private readonly TcpClient m_Talk = new();
        private readonly TcpListener m_Listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource m_Stop = new();
        private int m_Requests;

        public RogueSender(ServerHost host, ulong token, ModContent content, bool answers)
        {
            m_Listener.Start();
            ushort port = (ushort)((IPEndPoint)m_Listener.LocalEndpoint).Port;
            if (answers)
            {
                _ = Task.Run(AnswerAsync);
            }
            else
            {
                m_Listener.Stop();
            }

            int blocks = BlockPlan.Create(content).Blocks.Count;
            m_Talk.Connect(IPAddress.Loopback, host.Port);
            NetworkStream stream = m_Talk.GetStream();
            stream.Write(TransferProtocol.CreateRequest(token, TransferProtocol.TalkRequest));
            TransferProtocol.ReadLengthAsync(stream, m_Stop.Token).Wait();
            TransferProtocol.WriteFrameAsync(stream, writer =>
            {
                writer.Write((byte)SwarmRequest.Join);
                writer.Write(port);
                writer.Write(false);
                writer.Write(Enumerable.Repeat((byte)0xFF, (blocks + 7) / 8).ToArray());
            }, m_Stop.Token).Wait();
            TransferProtocol.ReadFrameAsync(stream, m_Stop.Token).Wait();
        }

        public int Requests => Volatile.Read(ref m_Requests);

        public void Dispose()
        {
            m_Stop.Cancel();
            m_Listener.Stop();
            m_Talk.Dispose();
        }

        private async Task AnswerAsync()
        {
            while (!m_Stop.IsCancellationRequested)
            {
                TcpClient client = await m_Listener.AcceptTcpClientAsync(m_Stop.Token);
                _ = Task.Run(async () =>
                {
                    using (client)
                    {
                        NetworkStream stream = client.GetStream();
                        byte[] request = new byte[TransferProtocol.RequestSize];
                        while (true)
                        {
                            await stream.ReadExactlyAsync(request, m_Stop.Token);
                            Interlocked.Increment(ref m_Requests);
                            await TransferProtocol.WriteLengthAsync(stream, BlockPlan.BlockSize, m_Stop.Token);
                            await stream.WriteAsync(new byte[BlockPlan.BlockSize], m_Stop.Token);
                        }
                    }
                });
            }
        }
    }
}
