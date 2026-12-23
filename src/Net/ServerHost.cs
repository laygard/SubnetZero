using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

public sealed record ServerStatus(int Players, double AverageTickMilliseconds, double WorstTickMilliseconds, long BytesPerSecond, long LateTicks);

/// <summary>Runs a server on its own thread, so a slow frame in the host's game never slows down the others.</summary>
public sealed class ServerHost : IDisposable
{
    private const int PortAttempts = 20;

    private readonly GameServer m_Server;
    private readonly LanDiscoveryResponder? m_Discovery;
    private readonly ModFileServer m_Files;
    private readonly Thread m_Thread;
    private volatile bool m_Stop;
    private volatile ServerStatus m_Status = new(0, 0, 0, 0, 0);
    private volatile Exception? m_Error;

    private ServerHost(GameServer server, LanDiscoveryResponder? discovery, ModFileServer files)
    {
        m_Files = files;
        m_Server = server;
        m_Discovery = discovery;
        m_Thread = new Thread(Run) { Name = "SubnetZero server", IsBackground = true, Priority = ThreadPriority.AboveNormal };
    }

    public int Port => m_Server.Port;

    /// <summary>Content of mods this computer has sent itself.</summary>
    public long ModBytesSent => m_Files.SentBytes;

    public GameSettings Settings => m_Server.Settings;
    /// <summary>New rules for the running server. They count from the next round on.</summary>
    public void ChangeSettings(GameSettings settings)
    {
        m_Files.MegabytesPerSecond = settings.ModMegabytesPerSecond;
        m_Server.ChangeSettings(settings);
    }

    public ServerStatus Status => m_Status;
    public uint Ticks => m_Server.Tick;

    /// <summary>False if the search port is taken by another program. Players can then only join by address.</summary>
    public bool IsDiscoverable => m_Discovery is not null;

    /// <summary>Set if the server stopped unexpectedly.</summary>
    public Exception? Error => m_Error;

    /// <exception cref="ModException">The map or mode does not exist.</exception>
    /// <exception cref="SocketException">No free port.</exception>
    public static ServerHost Start(GameSettings settings, ModContent content, int port = Protocol.DefaultGamePort, Action<string>? log = null)
    {
        var guard = new LanGuard();
        var tokens = new System.Collections.Concurrent.ConcurrentDictionary<ulong, bool>();
        (UdpDatagramSocket socket, ModFileServer files) = OpenSockets(content, port, tokens, settings.ModMegabytesPerSecond);
        GameServer server;
        try
        {
            server = new GameServer(settings, content, socket, guard, log, tokens);
        }
        catch
        {
            files.Dispose();
            socket.Dispose();
            throw;
        }

        LanDiscoveryResponder? discovery = null;
        try
        {
            discovery = new LanDiscoveryResponder(new LanGuard(), server.Describe);
        }
        catch (SocketException)
        {
            // Reported through IsDiscoverable; hosting still works.
        }

        var host = new ServerHost(server, discovery, files);
        host.m_Thread.Start();
        return host;
    }

    public void Dispose()
    {
        m_Stop = true;
        m_Thread.Join();
    }

    /// <summary>Game and mod files use the same port number, once as UDP and once as TCP.</summary>
    private static (UdpDatagramSocket Socket, ModFileServer Files) OpenSockets(
        ModContent content, int port, System.Collections.Concurrent.ConcurrentDictionary<ulong, bool> tokens, double megabytesPerSecond)
    {
        for (int attempt = 0; ; attempt++)
        {
            UdpDatagramSocket? socket = null;
            try
            {
                socket = new UdpDatagramSocket(IPAddress.Any, port == 0 ? 0 : port + attempt);
                return (socket, new ModFileServer(content, socket.LocalPort, tokens, megabytesPerSecond));
            }
            catch (SocketException) when (attempt < PortAttempts - 1)
            {
                // Another server is running on this computer. The search tells clients the actual port.
                socket?.Dispose();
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
            m_Files.Dispose();
            m_Server.Dispose();
        }
    }

    private void Loop()
    {
        double interval = (double)Stopwatch.Frequency / m_Server.Settings.TickRate;
        double next = Stopwatch.GetTimestamp();
        double total = 0;
        double worst = 0;
        long late = 0;
        long lastBytes = 0;
        int ticks = 0;
        while (!m_Stop)
        {
            long started = Stopwatch.GetTimestamp();
            m_Server.Step();
            m_Discovery?.Poll();
            double elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            total += elapsed;
            worst = Math.Max(worst, elapsed);
            if (++ticks == m_Server.Settings.TickRate)
            {
                m_Status = new ServerStatus(m_Server.PlayerCount, total / ticks, worst, m_Server.BytesSent - lastBytes, late);
                lastBytes = m_Server.BytesSent;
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
}
