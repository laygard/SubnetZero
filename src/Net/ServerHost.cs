using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using SubnetZero.Core;

namespace SubnetZero.Net;

public sealed record ServerStatus(int Players, double AverageTickMilliseconds, double WorstTickMilliseconds, long BytesPerSecond, long LateTicks);

/// <summary>Runs a server on its own thread, so a slow frame in the host's game never slows down the others.</summary>
public sealed class ServerHost : IDisposable
{
    private const int PortAttempts = 20;

    private readonly GameServer m_Server;
    private readonly LanDiscoveryResponder? m_Discovery;
    private readonly Thread m_Thread;
    private volatile bool m_Stop;
    private volatile ServerStatus m_Status = new(0, 0, 0, 0, 0);
    private volatile Exception? m_Error;

    private ServerHost(GameServer server, LanDiscoveryResponder? discovery)
    {
        m_Server = server;
        m_Discovery = discovery;
        m_Thread = new Thread(Run) { Name = "SubnetZero server", IsBackground = true, Priority = ThreadPriority.AboveNormal };
    }

    public int Port => m_Server.Port;
    public GameSettings Settings => m_Server.Settings;
    public ServerStatus Status => m_Status;
    public uint Ticks => m_Server.Tick;

    /// <summary>False if the search port is taken by another program. Players can then only join by address.</summary>
    public bool IsDiscoverable => m_Discovery is not null;

    /// <summary>Set if the server stopped unexpectedly.</summary>
    public Exception? Error => m_Error;

    public static ServerHost Start(GameSettings settings, int port = Protocol.DefaultGamePort)
    {
        var guard = new LanGuard();
        var server = new GameServer(settings, OpenSocket(port), guard);
        LanDiscoveryResponder? discovery = null;
        try
        {
            discovery = new LanDiscoveryResponder(new LanGuard(), server.Describe);
        }
        catch (SocketException)
        {
            // Reported through IsDiscoverable; hosting still works.
        }

        var host = new ServerHost(server, discovery);
        host.m_Thread.Start();
        return host;
    }

    public void Dispose()
    {
        m_Stop = true;
        m_Thread.Join();
    }

    private static UdpDatagramSocket OpenSocket(int port)
    {
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                return new UdpDatagramSocket(IPAddress.Any, port == 0 ? 0 : port + attempt);
            }
            catch (SocketException) when (attempt < PortAttempts - 1 && port != 0)
            {
                // Another server is running on this computer. The search tells clients the actual port.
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
