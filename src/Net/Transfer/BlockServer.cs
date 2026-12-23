using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace SubnetZero.Net;

/// <summary>
/// Request: magic number, token, SHA-256 of the wanted block. All zero asks for the list, all 0xFF opens the conversation with the coordinator.
/// Reply: length, then the content. A length of -1 means refused.
/// </summary>
internal static class TransferProtocol
{
    public const uint Magic = 0x464D5A53;
    public const int RequestSize = 4 + 8 + 32;
    public const int MaxListSize = 8 << 20;
    public const int MaxFrameSize = 1 << 20;

    public static string ListRequest { get; } = new('0', 64);
    public static string TalkRequest { get; } = new('F', 64);

    public static byte[] CreateRequest(ulong token, string sha256)
    {
        byte[] request = new byte[RequestSize];
        BinaryPrimitives.WriteUInt32LittleEndian(request, Magic);
        BinaryPrimitives.WriteUInt64LittleEndian(request.AsSpan(4), token);
        Convert.FromHexString(sha256).CopyTo(request, 12);
        return request;
    }

    public static async Task<long> ReadLengthAsync(Stream stream, CancellationToken stop)
    {
        byte[] length = new byte[8];
        await stream.ReadExactlyAsync(length, stop);
        return BinaryPrimitives.ReadInt64LittleEndian(length);
    }

    public static async Task WriteLengthAsync(Stream stream, long length, CancellationToken stop)
    {
        byte[] data = new byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(data, length);
        await stream.WriteAsync(data, stop);
    }

    public static async Task WriteFrameAsync(Stream stream, Action<BinaryWriter> write, CancellationToken stop)
    {
        using var memory = new MemoryStream();
        using var writer = new BinaryWriter(memory);
        writer.Write(0);
        write(writer);
        writer.Flush();
        memory.Position = 0;
        writer.Write((int)memory.Length - 4);
        writer.Flush();
        await stream.WriteAsync(memory.GetBuffer().AsMemory(0, (int)memory.Length), stop);
    }

    public static async Task<BinaryReader> ReadFrameAsync(Stream stream, CancellationToken stop)
    {
        byte[] length = new byte[4];
        await stream.ReadExactlyAsync(length, stop);
        int size = BinaryPrimitives.ReadInt32LittleEndian(length);
        if (size is < 0 or > MaxFrameSize)
        {
            throw new IOException("invalid message");
        }

        byte[] data = new byte[size];
        await stream.ReadExactlyAsync(data, stop);
        return new BinaryReader(new MemoryStream(data));
    }
}

/// <param name="Path">File on this computer. It may still be incomplete, but this part of it is not.</param>
internal readonly record struct BlockLocation(string Path, long Offset, int Size);

/// <summary>
/// Gives blocks of the active mods to participants of one server, on the computer of the host and on those of the players.
/// Everything is asked for by checksum. There is no way to ask for any other file.
/// </summary>
internal sealed class BlockServer : IDisposable
{
    private const int MaxConnections = 256;
    private const int ChunkSize = 1 << 16;

    private static readonly TimeSpan m_IdleTimeout = TimeSpan.FromSeconds(20);

    private readonly TcpListener m_Listener;
    private readonly LanGuard m_Guard = new();
    private readonly Func<ulong, bool> m_IsParticipant;
    private readonly Func<string, BlockLocation?> m_Locate;
    private readonly RateLimiter m_Limiter;
    private readonly CancellationTokenSource m_Stop = new();
    private int m_Connections;
    private long m_Sent;

    /// <param name="port">0 for any free one.</param>
    public BlockServer(int port, Func<ulong, bool> isParticipant, Func<string, BlockLocation?> locate, RateLimiter limiter)
    {
        m_IsParticipant = isParticipant;
        m_Locate = locate;
        m_Limiter = limiter;
        m_Listener = new TcpListener(IPAddress.Any, port);
        m_Listener.Start();
        Port = ((IPEndPoint)m_Listener.LocalEndpoint).Port;
        _ = AcceptAsync();
    }

    public int Port { get; }

    /// <summary>Content of mods that was sent, without the list and the coordination.</summary>
    public long SentBytes => Interlocked.Read(ref m_Sent);

    /// <summary>List of all mods. Only the host has one.</summary>
    public byte[]? List { get; init; }

    /// <summary>Takes over a connection for the coordination. Only on the host.</summary>
    public Func<NetworkStream, IPAddress, CancellationToken, Task>? Talk { get; init; }

    public void Dispose()
    {
        m_Stop.Cancel();
        m_Listener.Stop();
    }

    private async Task AcceptAsync()
    {
        while (!m_Stop.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await m_Listener.AcceptTcpClientAsync(m_Stop.Token);
            }
            catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                if (m_Stop.IsCancellationRequested)
                {
                    return;
                }

                continue;
            }

            if (client.Client.RemoteEndPoint is not IPEndPoint sender || !m_Guard.IsAllowed(sender.Address) || Volatile.Read(ref m_Connections) >= MaxConnections)
            {
                client.Dispose();
                continue;
            }

            Interlocked.Increment(ref m_Connections);
            _ = Task.Run(() => ServeAsync(client, sender.Address));
        }
    }

    private async Task ServeAsync(TcpClient client, IPAddress sender)
    {
        try
        {
            using (client)
            {
                client.NoDelay = true;
                NetworkStream stream = client.GetStream();
                byte[] request = new byte[TransferProtocol.RequestSize];
                while (true)
                {
                    using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(m_Stop.Token))
                    {
                        timeout.CancelAfter(m_IdleTimeout);
                        await stream.ReadExactlyAsync(request, timeout.Token);
                    }

                    if (BinaryPrimitives.ReadUInt32LittleEndian(request) != TransferProtocol.Magic || !m_IsParticipant(BinaryPrimitives.ReadUInt64LittleEndian(request.AsSpan(4))))
                    {
                        return;
                    }

                    string hash = Convert.ToHexString(request, 12, 32);
                    if (hash == TransferProtocol.TalkRequest && Talk is not null)
                    {
                        await TransferProtocol.WriteLengthAsync(stream, 0, m_Stop.Token);
                        await Talk(stream, sender, m_Stop.Token);
                        return;
                    }

                    if (hash == TransferProtocol.ListRequest && List is not null)
                    {
                        await TransferProtocol.WriteLengthAsync(stream, List.Length, m_Stop.Token);
                        await stream.WriteAsync(List, m_Stop.Token);
                    }
                    else
                    {
                        await SendAsync(stream, hash);
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException or SocketException or ObjectDisposedException or UnauthorizedAccessException)
        {
            // The other side left, or this one stops.
        }
        finally
        {
            Interlocked.Decrement(ref m_Connections);
        }
    }

    private async Task SendAsync(NetworkStream stream, string hash)
    {
        FileStream? file = null;
        BlockLocation block = default;
        if (m_Locate(hash) is BlockLocation found)
        {
            block = found;
            try
            {
                // Others may be writing the next blocks of the same file, or give it its final name.
                file = new FileStream(block.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1);
            }
            catch (IOException)
            {
                // Renamed at this very moment. The other side asks somebody else or again.
            }
        }

        if (file is null)
        {
            await TransferProtocol.WriteLengthAsync(stream, -1, m_Stop.Token);
            return;
        }

        await using (file)
        {
            await TransferProtocol.WriteLengthAsync(stream, block.Size, m_Stop.Token);
            byte[] buffer = new byte[ChunkSize];
            file.Position = block.Offset;
            for (int left = block.Size; left > 0;)
            {
                int size = await file.ReadAsync(buffer.AsMemory(0, Math.Min(left, buffer.Length)), m_Stop.Token);
                if (size == 0)
                {
                    throw new EndOfStreamException();
                }

                await m_Limiter.TakeAsync(size, m_Stop.Token);
                await stream.WriteAsync(buffer.AsMemory(0, size), m_Stop.Token);
                Interlocked.Add(ref m_Sent, size);
                left -= size;
            }
        }
    }
}
