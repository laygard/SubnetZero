using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using SubnetZero.Core;

namespace SubnetZero.Net;

public sealed record ServerAdvertisement(
    ulong InstanceId, ushort ProtocolVersion, string GameVersion, int GamePort, string Name,
    string ModeId, string MapId, int Players, int MaxPlayers, bool HasPassword)
{
    /// <summary>Fits into one packet together with the longest names.</summary>
    public const int MaxMods = 60;

    /// <summary>Active mods, each as a short checksum and its size. Players see before joining what they would have to load.</summary>
    public IReadOnlyList<(ulong Hash, int Kilobytes)> Mods { get; init; } = [];

    /// <summary>What the host has set. Null if the server does not tell it.</summary>
    public MatchInfo? Match { get; init; }
}

public sealed record FoundServer(IPEndPoint EndPoint, ServerAdvertisement Info, double PingMilliseconds)
{
    public bool IsCompatible => Info.ProtocolVersion == Protocol.Version;
    public bool IsFull => Info.Players >= Info.MaxPlayers;

    /// <summary>What joining would load: number of mods and their size.</summary>
    public (int Mods, int Kilobytes) Missing(ModCache cache)
    {
        List<(ulong Hash, int Kilobytes)> missing = Info.Mods.Where(mod => !cache.HasMod(mod.Hash)).ToList();
        return (missing.Count, missing.Sum(mod => mod.Kilobytes));
    }
}

/// <summary>Server side of the search: answers queries from the LAN.</summary>
public sealed class LanDiscoveryResponder : IDisposable
{
    private readonly IDatagramSocket m_Socket;
    private readonly LanGuard m_Guard;
    private readonly Func<ServerAdvertisement> m_Describe;
    private readonly PacketWriter m_Writer = new();
    private readonly byte[] m_Buffer = new byte[Protocol.MaxPacketSize];

    public LanDiscoveryResponder(LanGuard guard, Func<ServerAdvertisement> describe, int port = Protocol.DiscoveryPort)
    {
        m_Guard = guard;
        m_Describe = describe;
        // Shared, so several servers can run on one computer.
        m_Socket = new UdpDatagramSocket(IPAddress.Any, port, broadcast: true, shared: true);
    }

    public void Poll()
    {
        for (int i = 0; i < 64; i++)
        {
            int size = m_Socket.Receive(m_Buffer, out IPEndPoint sender);
            if (size == 0)
            {
                return;
            }

            if (!m_Guard.IsAllowed(sender.Address))
            {
                continue;
            }

            var reader = new PacketReader(m_Buffer.AsSpan(0, size));
            if (!reader.TryReadHeader(out PacketType type) || type != PacketType.DiscoveryQuery)
            {
                continue;
            }

            long timestamp = (long)reader.ULong();
            if (reader.Failed)
            {
                continue;
            }

            ServerAdvertisement info = m_Describe();
            m_Writer.Begin(PacketType.DiscoveryReply)
                .ULong((ulong)timestamp).ULong(info.InstanceId)
                .UShort(info.ProtocolVersion).Text(info.GameVersion)
                .UShort((ushort)info.GamePort).Text(info.Name).Text(info.ModeId).Text(info.MapId)
                .UShort((ushort)info.Players).UShort((ushort)info.MaxPlayers).Bool(info.HasPassword)
                .Byte((byte)Math.Min(info.Mods.Count, ServerAdvertisement.MaxMods));
            foreach ((ulong hash, int kilobytes) in info.Mods.Take(ServerAdvertisement.MaxMods))
            {
                m_Writer.ULong(hash).Int(kilobytes);
            }

            info.Match?.Write(m_Writer);

            m_Socket.Send(m_Writer.Data, sender);
        }
    }

    public void Dispose() => m_Socket.Dispose();
}

/// <summary>Client side of the search: asks on every network adapter and keeps a live list.</summary>
public sealed class LanDiscoveryScanner : IDisposable
{
    private const double QueryIntervalSeconds = 0.75;
    private const double ForgetAfterSeconds = 4;

    private readonly Dictionary<ulong, Entry> m_Servers = [];
    private readonly List<(IDatagramSocket Socket, IPEndPoint[] Targets)> m_Channels = [];
    private readonly LanGuard m_Guard = new();
    private readonly PacketWriter m_Writer = new();
    private readonly byte[] m_Buffer = new byte[Protocol.MaxPacketSize];
    private readonly int m_Port;
    private readonly NetworkWatch m_Watch;
    private IReadOnlyList<LocalNetwork>? m_Networks;
    private string m_KnownNetworks = "";
    private long m_LastQuery;

    public LanDiscoveryScanner(int port = Protocol.DiscoveryPort, NetworkWatch? watch = null)
    {
        m_Port = port;
        m_Watch = watch ?? NetworkWatch.Shared;
    }

    public IReadOnlyList<FoundServer> Servers => m_Servers.Values
        .Select(entry => entry.Server)
        .OrderBy(server => server.Info.Name, StringComparer.OrdinalIgnoreCase)
        .ThenBy(server => server.Info.InstanceId)
        .ToList();

    /// <summary>Call every frame while the server list is open.</summary>
    public void Poll()
    {
        // New adapters are asked at once. This computer itself is asked before any of them is known.
        if (RefreshChannels() || Stopwatch.GetElapsedTime(m_LastQuery).TotalSeconds >= QueryIntervalSeconds)
        {
            SendQueries();
            m_LastQuery = Stopwatch.GetTimestamp();
        }

        foreach ((IDatagramSocket socket, _) in m_Channels)
        {
            int size;
            while ((size = socket.Receive(m_Buffer, out IPEndPoint sender)) > 0)
            {
                ReadReply(m_Buffer.AsSpan(0, size), sender);
            }
        }

        foreach (ulong id in m_Servers.Where(pair => Stopwatch.GetElapsedTime(pair.Value.LastSeen).TotalSeconds > ForgetAfterSeconds)
                     .Select(pair => pair.Key).ToList())
        {
            m_Servers.Remove(id);
        }
    }

    public void Dispose()
    {
        foreach ((IDatagramSocket socket, _) in m_Channels)
        {
            socket.Dispose();
        }

        m_Channels.Clear();
    }

    /// <returns>Whether there are new ones.</returns>
    private bool RefreshChannels()
    {
        IReadOnlyList<LocalNetwork> networks = m_Watch.Get(TimeSpan.FromSeconds(QueryIntervalSeconds));
        if (ReferenceEquals(networks, m_Networks))
        {
            return false;
        }

        m_Networks = networks;
        string key = string.Join(";", networks);
        if (m_Channels.Count > 0 && key == m_KnownNetworks)
        {
            return false;
        }

        Dispose();
        m_KnownNetworks = key;
        // One socket per adapter: a single socket would only broadcast on the default route.
        TryAddChannel(IPAddress.Loopback, IPAddress.Loopback);
        foreach (LocalNetwork network in networks)
        {
            TryAddChannel(network.Address, network.Broadcast, IPAddress.Broadcast);
        }

        return true;
    }

    private void TryAddChannel(IPAddress local, params IPAddress[] targets)
    {
        try
        {
            var socket = new UdpDatagramSocket(local, 0, broadcast: true);
            m_Channels.Add((socket, targets.Distinct().Select(target => new IPEndPoint(target, m_Port)).ToArray()));
        }
        catch (SocketException)
        {
            // The adapter disappeared in the meantime. The others still work.
        }
    }

    private void SendQueries()
    {
        m_Writer.Begin(PacketType.DiscoveryQuery).ULong((ulong)Stopwatch.GetTimestamp());
        foreach ((IDatagramSocket socket, IPEndPoint[] targets) in m_Channels)
        {
            foreach (IPEndPoint target in targets)
            {
                socket.Send(m_Writer.Data, target);
            }
        }
    }

    private void ReadReply(ReadOnlySpan<byte> data, IPEndPoint sender)
    {
        var reader = new PacketReader(data);
        if (!m_Guard.IsAllowed(sender.Address) || !reader.TryReadHeader(out PacketType type) || type != PacketType.DiscoveryReply)
        {
            return;
        }

        long sentAt = (long)reader.ULong();
        ulong instance = reader.ULong();
        ushort version = reader.UShort();
        string gameVersion = TextRules.Clean(reader.Text(), 16);
        ServerAdvertisement info;
        if (version == Protocol.Version)
        {
            info = new ServerAdvertisement(
                instance, version, gameVersion, reader.UShort(), TextRules.Clean(reader.Text(), TextRules.MaxServerNameLength),
                TextRules.Clean(reader.Text(), 32), TextRules.Clean(reader.Text(), 32), reader.UShort(), reader.UShort(), reader.Bool());
            var mods = new (ulong, int)[Math.Min(reader.Byte(), (byte)ServerAdvertisement.MaxMods)];
            for (int i = 0; i < mods.Length; i++)
            {
                mods[i] = (reader.ULong(), Math.Max(0, reader.Int()));
            }

            info = info with { Mods = mods, Match = MatchInfo.Read(ref reader) };
        }
        else
        {
            // Unknown layout from here on. Still list the server, so players see why they cannot join.
            info = new ServerAdvertisement(instance, version, gameVersion, 0, sender.Address.ToString(), "", "", 0, 0, false);
        }

        double ping = Stopwatch.GetElapsedTime(sentAt).TotalMilliseconds;
        if (reader.Failed || ping < 0 || ping > ForgetAfterSeconds * 1000)
        {
            return;
        }

        var found = new FoundServer(new IPEndPoint(sender.Address, info.GamePort), info, ping);
        // A server can be reachable over several adapters. Keep the first address that worked and smooth its ping.
        if (m_Servers.TryGetValue(instance, out Entry? known))
        {
            if (!known.Server.EndPoint.Equals(found.EndPoint))
            {
                return;
            }

            found = found with { PingMilliseconds = (known.Server.PingMilliseconds * 0.7) + (ping * 0.3) };
        }

        m_Servers[instance] = new Entry(found, Stopwatch.GetTimestamp());
    }

    private sealed record Entry(FoundServer Server, long LastSeen);
}
