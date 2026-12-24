using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Threading;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Adds delay, jitter and loss to a real socket, in both directions.</summary>
internal sealed class BadNetworkSocket(IDatagramSocket inner, double delayMs, double jitterMs, double loss, int seed) : IDatagramSocket
{
    private readonly PriorityQueue<(byte[] Data, IPEndPoint Peer), double> m_Outgoing = new();
    private readonly PriorityQueue<(byte[] Data, IPEndPoint Peer), double> m_Incoming = new();
    private readonly Random m_Random = new(seed);
    private readonly byte[] m_Buffer = new byte[2048];

    public int LocalPort => inner.LocalPort;

    private static double Now => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;

    public int Receive(byte[] buffer, out IPEndPoint sender)
    {
        while (m_Outgoing.TryPeek(out var packet, out double due) && due <= Now)
        {
            m_Outgoing.Dequeue();
            inner.Send(packet.Data, packet.Peer);
        }

        int size;
        while ((size = inner.Receive(m_Buffer, out IPEndPoint from)) > 0)
        {
            Enqueue(m_Incoming, m_Buffer.AsSpan(0, size), from);
        }

        if (m_Incoming.TryPeek(out var next, out double ready) && ready <= Now)
        {
            m_Incoming.Dequeue();
            next.Data.CopyTo(buffer, 0);
            sender = next.Peer;
            return next.Data.Length;
        }

        sender = new IPEndPoint(IPAddress.Any, 0);
        return 0;
    }

    public void Send(ReadOnlySpan<byte> data, IPEndPoint target) => Enqueue(m_Outgoing, data, target);

    public void Dispose() => inner.Dispose();

    private void Enqueue(PriorityQueue<(byte[], IPEndPoint), double> queue, ReadOnlySpan<byte> data, IPEndPoint peer)
    {
        if (m_Random.NextDouble() >= loss)
        {
            queue.Enqueue((data.ToArray(), peer), Now + delayMs + (m_Random.NextDouble() * jitterMs));
        }
    }
}

/// <summary>Lets tests pretend that packets come from any address.</summary>
internal sealed class FakeSocket : IDatagramSocket
{
    public readonly Queue<(byte[] Data, IPEndPoint Sender)> Incoming = new();
    public readonly List<IPEndPoint> SentTo = [];

    public int LocalPort => 1;

    public int Receive(byte[] buffer, out IPEndPoint sender)
    {
        if (!Incoming.TryDequeue(out var packet))
        {
            sender = new IPEndPoint(IPAddress.Any, 0);
            return 0;
        }

        packet.Data.CopyTo(buffer, 0);
        sender = packet.Sender;
        return packet.Data.Length;
    }

    public void Send(ReadOnlySpan<byte> data, IPEndPoint target) => SentTo.Add(target);

    public void Dispose()
    {
    }
}

/// <summary>A server and its clients, driven in real time by one thread.</summary>
internal sealed class TestMatch : IDisposable
{
    public readonly GameServer Server;
    public readonly List<TestPlayer> Players = [];

    /// <summary>The simple hall without spawn protection, so tests can aim and count exactly.</summary>
    public static GameSettings Defaults => new() { MapId = "base:testhall", RespawnSeconds = 0.5f, SpawnProtectionSeconds = 0 };

    public static string ModsFolder { get; } = ModContent.FindModsFolder(AppContext.BaseDirectory)!;

    public static ModContent BaseContent { get; } = ModContent.LoadFolders([ModsFolder], []);

    public readonly List<string> Log = [];
    public readonly ModCache Cache;

    private long m_NextTick = Stopwatch.GetTimestamp();

    public TestMatch(GameSettings? settings = null, ModContent? content = null)
    {
        Server = new GameServer(settings ?? Defaults, content ?? BaseContent, new UdpDatagramSocket(IPAddress.Loopback, 0), log: Log.Add);
        Cache = new ModCache(System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"subnetzero-{Guid.NewGuid():N}"), content ?? BaseContent);
    }

    public IPEndPoint EndPoint => new(IPAddress.Loopback, Server.Port);

    public TestPlayer Join(string name, string password = "", double delayMs = 0, double jitterMs = 0, double loss = 0, ulong key = 0, bool waits = false)
    {
        IDatagramSocket socket = new UdpDatagramSocket(IPAddress.Loopback, 0);
        if (delayMs > 0 || jitterMs > 0 || loss > 0)
        {
            socket = new BadNetworkSocket(socket, delayMs, jitterMs, loss, seed: 1234);
        }

        var player = new TestPlayer(new GameClient(EndPoint, name, password, Cache, socket) { PlayerKey = key });
        Players.Add(player);
        RunUntil(() => player.Client.Status is ClientStatus.Connected or ClientStatus.Disconnected, 6, $"{name} gets an answer");
        if (player.Client.Status == ClientStatus.Connected && !waits)
        {
            RunUntil(() => player.Client.Alive, 2, $"{name} is alive");
        }

        return player;
    }

    public void Run(double seconds, Action? eachTick = null)
    {
        for (int i = 0; i < seconds * Server.Settings.TickRate; i++)
        {
            Step();
            eachTick?.Invoke();
        }
    }

    public void RunUntil(Func<bool> condition, double timeoutSeconds, string what)
    {
        long started = Stopwatch.GetTimestamp();
        while (!condition())
        {
            Check.That(Stopwatch.GetElapsedTime(started).TotalSeconds < timeoutSeconds, $"timed out: {what}");
            Step();
        }
    }

    public void Dispose()
    {
        foreach (TestPlayer player in Players)
        {
            player.Client.Dispose();
        }

        Server.Dispose();
    }

    private void Step()
    {
        m_NextTick = Math.Max(m_NextTick + (Stopwatch.Frequency / Server.Settings.TickRate), Stopwatch.GetTimestamp() - Stopwatch.Frequency / 20);
        while (Stopwatch.GetTimestamp() < m_NextTick)
        {
            Thread.Sleep(1);
        }

        foreach (TestPlayer player in Players)
        {
            player.Update();
        }

        Server.Step();
    }
}

internal sealed class TestPlayer(GameClient client)
{
    public readonly GameClient Client = client;
    public readonly List<GameEvent> Shots = [];
    public readonly List<GameEvent> Hits = [];

    /// <summary>Own shots as this player saw them at once, before the server knew about them.</summary>
    public readonly List<Shot> Predicted = [];
    public byte Slot;
    public InputButtons Buttons;
    public float Yaw;
    public float Pitch;

    public void Update()
    {
        Client.Poll();
        if (Client.Tick(Buttons, Yaw, Pitch, Slot) is Shot shot)
        {
            Predicted.Add(shot);
        }

        while (Client.TryGetEvent(out GameEvent item))
        {
            (item.IsHit ? Hits : Shots).Add(item);
        }
    }

    /// <summary>Presses only the key of one mod action.</summary>
    public void Press(string id)
    {
        int index = Client.Actions.ToList().FindIndex(action => action.Id == id);
        Check.That(index >= 0, $"unknown action {id}");
        Client.HeldActions = (ushort)(1 << index);
    }

    /// <summary>Aims at another player exactly as shown on this player's screen.</summary>
    public bool AimAt(ushort playerId, float height)
    {
        foreach (PlayerSnapshot other in Client.GetRemotePlayers())
        {
            if (other.PlayerId == playerId)
            {
                System.Numerics.Vector3 direction = System.Numerics.Vector3.Normalize(
                    other.Position + new System.Numerics.Vector3(0, height, 0) - Client.State.EyePosition);
                Yaw = MathF.Atan2(-direction.X, -direction.Z);
                Pitch = MathF.Asin(direction.Y);
                return other.Alive;
            }
        }

        return false;
    }
}
