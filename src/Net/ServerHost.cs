using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

public sealed record ServerStatus(int Players, double AverageTickMilliseconds, double WorstTickMilliseconds, long BytesPerSecond, long LateTicks);

/// <summary>Runs a server on its own thread, so a slow frame in the host's game never slows down the others.</summary>
public sealed partial class ServerHost : IDisposable
{
    // Windows keeps whole ranges of ports for itself, but only for TCP. The next free one can be far away.
    private const int AnyPortAttempts = 500;
    private const int PortAttempts = 20;

    private readonly LanDiscoveryResponder? m_Discovery;
    private readonly Thread m_Thread;
    private readonly Action<string>? m_Log;
    private readonly Evening m_Evening;
    private readonly HashSet<string> m_TrustedLibraries;
    private volatile Running m_Running;
    private volatile Plan? m_Next;
    private volatile bool m_Stop;
    private volatile ServerStatus m_Status = new(0, 0, 0, 0, 0);
    private volatile Exception? m_Error;

    private ServerHost(Running running, HashSet<string> trustedLibraries, Evening evening, Action<string>? log)
    {
        m_Running = running;
        m_Evening = evening;
        Port = running.Server.Port;
        m_TrustedLibraries = trustedLibraries;
        m_Log = log;
        try
        {
            m_Discovery = new LanDiscoveryResponder(new LanGuard(), () => m_Running.Server.Describe());
        }
        catch (SocketException)
        {
            // Reported through IsDiscoverable; hosting still works.
        }

        m_Thread = new Thread(Run) { Name = "SubnetZero server", IsBackground = true, Priority = ThreadPriority.AboveNormal };
    }

    /// <summary>Stays the same when the mods change, also in the moment between the old and the new server.</summary>
    public int Port { get; }

    /// <summary>Content of mods this computer has sent itself.</summary>
    public long ModBytesSent => m_Running.Files.SentBytes;

    public GameSettings Settings => m_Running.Server.Settings;


    /// <summary>New rules for the running server. They count from the next round on.</summary>
    public void ChangeSettings(GameSettings settings)
    {
        m_Running.Files.MegabytesPerSecond = ModSpeed(settings);
        m_Running.Server.ChangeSettings(settings);
        ChangeSettingsOfPlan(settings);
    }

    /// <summary>Use and success of every weapon since the start, or since the mods were changed.</summary>
    public IReadOnlyList<WeaponStatistic> Statistics => m_Running.Server.GetStatistics();

    public ServerStatus Status => m_Status;
    public uint Ticks => m_Running.Server.Tick;

    /// <summary>False if the search port is taken by another program. Players can then only join by address.</summary>
    public bool IsDiscoverable => m_Discovery is not null;

    /// <summary>Set if the server stopped unexpectedly.</summary>
    public Exception? Error => m_Error;

    /// <summary>
    /// Other mods, from the next match on. Everybody gets what is new automatically, and the match waits for them for a while.
    /// Reads all new files, so better not on the thread that draws the picture.
    /// </summary>
    /// <param name="now">Ends the running match at once.</param>
    /// <exception cref="ModException">The mods do not work. Then everything stays as it is.</exception>
    public void ChangeMods(ModContent content, GameSettings settings, IEnumerable<string>? trustedLibraries = null, bool now = false)
    {
        m_TrustedLibraries.UnionWith(trustedLibraries ?? []);
        if (!content.Maps.ContainsKey(settings.MapId) || !content.Modes.ContainsKey(settings.ModeId))
        {
            throw new ModException($"'{settings.MapId}' or '{settings.ModeId}' does not exist with these mods.");
        }

        using (var trial = new CSharpLoader())
        {
            LoadLibraries(content, trial, m_TrustedLibraries);
        }

        m_Next = new Plan(content, BlockPlan.Create(content), settings, now);
    }

    /// <param name="trustedLibraries">Checksums of C# libraries the user has agreed to.</param>
    /// <param name="evening">What was counted before, for the awards. Null begins a new evening.</param>
    /// <exception cref="ModException">The map or mode does not exist.</exception>
    /// <exception cref="SocketException">No free port.</exception>
    public static ServerHost Start(GameSettings settings, ModContent content, int port = Protocol.DefaultGamePort, Action<string>? log = null, IEnumerable<string>? trustedLibraries = null, Evening? evening = null)
    {
        HashSet<string> trusted = [.. trustedLibraries ?? []];
        evening ??= new Evening();
        var host = new ServerHost(Open(new Plan(content, BlockPlan.Create(content), settings, false), port, port == 0 ? AnyPortAttempts : PortAttempts, 0, trusted, evening, log), trusted, evening, log);
        host.m_Thread.Start();
        return host;
    }

    public void Dispose()
    {
        m_Stop = true;
        m_Thread.Join();
    }

    /// <summary>The host may have chosen another speed under the rules.</summary>
    private static double ModSpeed(GameSettings settings) => CommonRules.Apply(settings, settings.Rules).ModMegabytesPerSecond;

    private static Running Open(Plan plan, int port, int attempts, int expectedPlayers, HashSet<string> trusted, Evening evening, Action<string>? log)
    {
        var tokens = new ConcurrentDictionary<ulong, bool>();
        (UdpDatagramSocket socket, ModFileServer files) = OpenSockets(plan, port, attempts, tokens);
        var libraries = new CSharpLoader();
        try
        {
            var server = new GameServer(plan.Settings, plan.Content, socket, new LanGuard(), log, tokens, LoadLibraries(plan.Content, libraries, trusted)) { ExpectedPlayers = expectedPlayers, Evening = evening };
            return new Running(server, files, libraries);
        }
        catch
        {
            libraries.Dispose();
            files.Dispose();
            socket.Dispose();
            throw;
        }
    }

    private static List<(string, IServerMod)> LoadLibraries(ModContent content, CSharpLoader loader, HashSet<string> trusted) =>
        content.CSharpMods.Select(mod => (mod.ModId, loader.Load<IServerMod>(mod, trusted.Contains))).ToList();

    /// <summary>Game and mod files use the same port number, once as UDP and once as TCP.</summary>
    private static (UdpDatagramSocket Socket, ModFileServer Files) OpenSockets(Plan plan, int port, int attempts, ConcurrentDictionary<ulong, bool> tokens)
    {
        for (int attempt = 0; ; attempt++)
        {
            UdpDatagramSocket? socket = null;
            try
            {
                socket = new UdpDatagramSocket(IPAddress.Any, port == 0 ? 0 : port + attempt);
                return (socket, new ModFileServer(plan.Content, plan.Blocks, socket.LocalPort, tokens, ModSpeed(plan.Settings)));
            }
            catch (SocketException) when (attempt < attempts - 1)
            {
                // Another server is running on this computer. The search tells clients the actual port.
                socket?.Dispose();
            }
        }
    }

    /// <summary>Ends the old server and starts the new one at the same address. The players come back by themselves.</summary>
    private void Replace(Plan plan)
    {
        int players = m_Running.Server.PlayerCount;
        m_Running.Server.RequestReload();
        m_Running.Dispose();
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                m_Running = Open(plan, Port, 1, players, m_TrustedLibraries, m_Evening, m_Log);
                return;
            }
            catch (SocketException) when (attempt < 40 && !m_Stop)
            {
                // The system may need a moment until the address is free again.
                Thread.Sleep(50);
            }
        }
    }

    private void Run()
    {
        try
        {
            Loop();
        }
        catch (Exception exception)
        {
            m_Error = exception;
        }
        finally
        {
            m_Discovery?.Dispose();
            m_Running.Dispose();
        }
    }

    private void Loop()
    {
        GameServer server = m_Running.Server;
        ModContent? announced = null;
        double interval = (double)Stopwatch.Frequency / server.Settings.TickRate;
        double next = Stopwatch.GetTimestamp();
        double total = 0;
        double worst = 0;
        long late = 0;
        long lastBytes = 0;
        int ticks = 0;
        while (!m_Stop)
        {
            if (m_Next is Plan plan)
            {
                if (plan.Now || server.ReloadRequested)
                {
                    // Something newer may have arrived in this moment. It is next then.
                    Interlocked.CompareExchange(ref m_Next, null, plan);
                    Replace(plan);
                    server = m_Running.Server;
                    announced = null;
                    lastBytes = 0;
                    next = Stopwatch.GetTimestamp();
                }
                else if (announced != plan.Content)
                {
                    announced = plan.Content;
                    server.ReloadAfterMatch();
                    server.Announce("mods.after_match");
                }
            }

            AnswerQuestions(server);
            long started = Stopwatch.GetTimestamp();
            server.Step();
            m_Discovery?.Poll();
            double elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            total += elapsed;
            worst = Math.Max(worst, elapsed);
            if (++ticks == server.Settings.TickRate)
            {
                m_Status = new ServerStatus(server.PlayerCount, total / ticks, worst, server.BytesSent - lastBytes, late);
                lastBytes = server.BytesSent;
                (total, worst, ticks) = (0, 0, 0);
            }

            next += interval;
            double behind = Stopwatch.GetTimestamp() - next;
            if (behind > interval * 8)
            {
                // The computer was asleep or badly overloaded. Continue from now instead of racing to catch up.
                late += (long)(behind / interval);
                next = Stopwatch.GetTimestamp();
            }

            while (!m_Stop)
            {
                double remaining = (next - Stopwatch.GetTimestamp()) * 1000 / Stopwatch.Frequency;
                if (remaining <= 0)
                {
                    break;
                }

                // Sleep is only accurate to a few milliseconds on Windows, so the rest is spent yielding.
                if (remaining > 2)
                {
                    Thread.Sleep(1);
                }
                else
                {
                    Thread.Yield();
                }
            }
        }
    }

    private sealed record Plan(ModContent Content, BlockPlan Blocks, GameSettings Settings, bool Now);

    private sealed record Running(GameServer Server, ModFileServer Files, CSharpLoader Libraries) : IDisposable
    {
        public void Dispose()
        {
            Files.Dispose();
            Server.Dispose();
            Libraries.Dispose();
        }
    }
}
