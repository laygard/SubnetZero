using System;
using System.Net;
using System.Net.Sockets;

namespace SubnetZero.Net;

/// <summary>
/// Unreliable packet transport. Server and client only know this interface,
/// so another transport or a simulated bad network can be plugged in.
/// </summary>
public interface IDatagramSocket : IDisposable
{
    int LocalPort { get; }

    /// <summary>Returns the packet size, or 0 if nothing is waiting.</summary>
    int Receive(byte[] buffer, out IPEndPoint sender);

    void Send(ReadOnlySpan<byte> data, IPEndPoint target);
}

public sealed class UdpDatagramSocket : IDatagramSocket
{
    private const int WindowsSioUdpConnReset = -1744830452;

    private readonly Socket m_Socket;

    public UdpDatagramSocket(IPAddress address, int port, bool broadcast = false, bool shared = false)
    {
        m_Socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp)
        {
            Blocking = false,
            EnableBroadcast = broadcast,
        };
        try
        {
            if (shared)
            {
                m_Socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            }

            if (OperatingSystem.IsWindows())
            {
                // Otherwise one unreachable client would make every later receive fail.
                m_Socket.IOControl(WindowsSioUdpConnReset, new byte[4], null);
            }

            m_Socket.ReceiveBufferSize = 1 << 20;
            m_Socket.SendBufferSize = 1 << 20;
            m_Socket.Bind(new IPEndPoint(address, port));
        }
        catch
        {
            m_Socket.Dispose();
            throw;
        }
    }

    public int LocalPort => ((IPEndPoint)m_Socket.LocalEndPoint!).Port;

    public int Receive(byte[] buffer, out IPEndPoint sender)
    {
        while (true)
        {
            EndPoint from = new IPEndPoint(IPAddress.Any, 0);
            try
            {
                int size = m_Socket.ReceiveFrom(buffer, ref from);
                sender = (IPEndPoint)from;
                if (size > 0)
                {
                    return size;
                }
            }
            catch (SocketException exception) when (exception.SocketErrorCode is SocketError.MessageSize or SocketError.ConnectionReset or SocketError.ConnectionRefused)
            {
                // Oversized packet or an earlier send that nobody received: skip it and look at the next one.
            }
            catch (SocketException)
            {
                sender = (IPEndPoint)from;
                return 0;
            }
        }
    }

    public void Send(ReadOnlySpan<byte> data, IPEndPoint target)
    {
        try
        {
            m_Socket.SendTo(data, SocketFlags.None, target);
        }
        catch (SocketException)
        {
            // Same as a lost packet. The protocol repeats everything that matters.
        }
    }

    public void Dispose() => m_Socket.Dispose();
}
