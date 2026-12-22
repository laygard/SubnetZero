using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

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
/// Enforces "LAN only": accepts loopback and addresses in the subnets of this computer's own
/// network adapters. Everything else is dropped before a packet is even parsed.
/// </summary>
public sealed class LanGuard
{
    private const int WidestAllowedPrefix = 8;

    private static readonly TimeSpan m_RefreshInterval = TimeSpan.FromSeconds(5);

    private readonly Func<IReadOnlyList<LocalNetwork>> m_ReadNetworks;
    private IReadOnlyList<LocalNetwork> m_Networks = [];
    private long m_NextRefresh;

    public LanGuard(Func<IReadOnlyList<LocalNetwork>>? readNetworks = null)
    {
        m_ReadNetworks = readNetworks ?? ReadLocalNetworks;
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

        // Adapters can change while a server runs, for example when Wi-Fi reconnects.
        if (Environment.TickCount64 >= m_NextRefresh)
        {
            m_Networks = m_ReadNetworks();
            m_NextRefresh = Environment.TickCount64 + (long)m_RefreshInterval.TotalMilliseconds;
        }

        foreach (LocalNetwork network in m_Networks)
        {
            // A prefix this short is not a LAN but a misconfiguration that would admit the internet.
            if (network.PrefixLength >= WidestAllowedPrefix && network.Contains(address))
            {
                return true;
            }
        }

        return false;
    }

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
