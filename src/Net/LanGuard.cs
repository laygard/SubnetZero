using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace SubnetZero.Net;

/// <summary>An IPv4 address of this computer together with its subnet.</summary>
public sealed record LocalNetwork(IPAddress Address, int PrefixLength)
{
    public IPAddress Broadcast => FromBits(ToBits(Address) | ~Mask);

    private uint Mask => PrefixLength == 0 ? 0 : uint.MaxValue << (32 - PrefixLength);

    public bool Contains(IPAddress address) => (ToBits(address) & Mask) == (ToBits(Address) & Mask);

    private static uint ToBits(IPAddress address)
    {
        Span<byte> bytes = stackalloc byte[4];
        address.TryWriteBytes(bytes, out _);
        return ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
    }

    private static IPAddress FromBits(uint bits) =>
        new([(byte)(bits >> 24), (byte)(bits >> 16), (byte)(bits >> 8), (byte)bits]);
}

/// <summary>
/// Knows the adapters of this computer without ever making anybody wait. Usually the system answers within milliseconds,
/// but Windows sometimes takes seconds, and neither a picture nor a tick of the server may last that long.
/// </summary>
public sealed class NetworkWatch(Func<IReadOnlyList<LocalNetwork>> read)
{
    private volatile IReadOnlyList<LocalNetwork> m_Known = [];
    private long m_ReadAt = long.MinValue / 2;
    private int m_IsReading;

    /// <summary>One for the whole game, so a server and a search do not both ask the system.</summary>
    public static NetworkWatch Shared { get; } = new(LanGuard.ReadLocalNetworks);

    /// <summary>What was read last, nothing before the first time. Reads again in the background once it is older than this.</summary>
    public IReadOnlyList<LocalNetwork> Get(TimeSpan oldest)
    {
        if (Environment.TickCount64 - Interlocked.Read(ref m_ReadAt) >= oldest.TotalMilliseconds && Interlocked.CompareExchange(ref m_IsReading, 1, 0) == 0)
        {
            Task.Factory.StartNew(Read, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        return m_Known;
    }

    private void Read()
    {
        try
        {
            m_Known = read();
        }
        catch (NetworkInformationException)
        {
            // The adapters are changing right now. What was known stays until the next time.
        }
        finally
        {
            Interlocked.Exchange(ref m_ReadAt, Environment.TickCount64);
            Volatile.Write(ref m_IsReading, 0);
        }
    }
}

/// <summary>
/// Enforces "LAN only": accepts loopback and addresses in the subnets of this computer's own
/// network adapters. Everything else is dropped before a packet is even parsed.
/// </summary>
public sealed class LanGuard
{
    private const int WidestAllowedPrefix = 8;

    private static readonly TimeSpan m_RefreshInterval = TimeSpan.FromSeconds(5);

    private readonly Func<IReadOnlyList<LocalNetwork>> m_ReadNetworks;

    public LanGuard(Func<IReadOnlyList<LocalNetwork>>? readNetworks = null)
    {
        // Adapters can change while a server runs, for example when Wi-Fi reconnects.
        m_ReadNetworks = readNetworks ?? (() => NetworkWatch.Shared.Get(m_RefreshInterval));
        // Whoever asks before the answer is there gets none, and asks again. Asking here makes that rare.
        m_ReadNetworks();
    }

    public bool IsAllowed(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetwork)
        {
            return false;
        }

        if (IPAddress.IsLoopback(address))
        {
            return true;
        }

        foreach (LocalNetwork network in m_ReadNetworks())
        {
            // A prefix this short is not a LAN but a misconfiguration that would admit the internet.
            if (network.PrefixLength >= WidestAllowedPrefix && network.Contains(address))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Asks the system and waits for it. Better not on a thread that somebody waits for.</summary>
    public static IReadOnlyList<LocalNetwork> ReadLocalNetworks()
    {
        var result = new List<LocalNetwork>();
        foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus is not (OperationalStatus.Up or OperationalStatus.Unknown)
                || adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback)
            {
                continue;
            }

            foreach (UnicastIPAddressInformation info in adapter.GetIPProperties().UnicastAddresses)
            {
                if (info.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(info.Address))
                {
                    result.Add(new LocalNetwork(info.Address, info.PrefixLength));
                }
            }
        }

        return result;
    }
}
