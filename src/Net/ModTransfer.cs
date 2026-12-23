using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

internal sealed record TransferMod(string Id, string Version, IReadOnlyList<ModFile> Files);

/// <summary>
/// Request: magic number, session token, SHA-256 of the wanted file (all zero for the list of files).
/// Reply: length, then the content. A length of -1 means refused.
/// </summary>
internal static class TransferProtocol
{
    public const uint Magic = 0x464D5A53;
    public const int RequestSize = 4 + 8 + 32;
    public const int MaxListSize = 8 << 20;
}

/// <summary>Host side: gives the files of the active mods to players who have joined. Never anything else.</summary>
internal sealed class ModFileServer : IDisposable
{
    private const int MaxConnections = 128;

    private static readonly TimeSpan m_IdleTimeout = TimeSpan.FromSeconds(20);

    private readonly TcpListener m_Listener;
    private readonly LanGuard m_Guard = new();
    private readonly ConcurrentDictionary<ulong, bool> m_Tokens;
    private readonly Dictionary<string, string> m_Files = [];
    private readonly byte[] m_List;
    private readonly CancellationTokenSource m_Stop = new();
    private int m_Connections;

    public ModFileServer(ModContent content, int port, ConcurrentDictionary<ulong, bool> tokens)
    {
        m_Tokens = tokens;
        IReadOnlyList<(string Mod, ModFile File)> files = content.TransferableFiles();
        foreach ((string mod, ModFile file) in files)
        {
            m_Files[file.Sha256] = content.Locate($"{mod}:{file.Path}");
        }

        m_List = JsonSerializer.SerializeToUtf8Bytes(content.Mods
            .Select(mod => new TransferMod(mod.Id, mod.Version, files.Where(entry => entry.Mod == mod.Id).Select(entry => entry.File).ToList())).ToList());
        m_Listener = new TcpListener(IPAddress.Any, port);
        m_Listener.Start();
        _ = AcceptAsync();
    }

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

            bool allowed = client.Client.RemoteEndPoint is IPEndPoint sender && m_Guard.IsAllowed(sender.Address);
            if (!allowed || Volatile.Read(ref m_Connections) >= MaxConnections)
            {
                client.Dispose();
                continue;
            }

            Interlocked.Increment(ref m_Connections);
            _ = Task.Run(() => ServeAsync(client));
        }
    }

    private async Task ServeAsync(TcpClient client)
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
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(m_Stop.Token);
                    timeout.CancelAfter(m_IdleTimeout);
                    await stream.ReadExactlyAsync(request, timeout.Token);
                    bool valid = BinaryPrimitives.ReadUInt32LittleEndian(request) == TransferProtocol.Magic
                        && m_Tokens.ContainsKey(BinaryPrimitives.ReadUInt64LittleEndian(request.AsSpan(4)));
                    if (!valid)
                    {
                        return;
                    }

                    string hash = Convert.ToHexString(request, 12, 32);
                    byte[] length = new byte[8];
                    if (hash.All(digit => digit == '0'))
                    {
                        BinaryPrimitives.WriteInt64LittleEndian(length, m_List.Length);
                        await stream.WriteAsync(length, m_Stop.Token);
                        await stream.WriteAsync(m_List, m_Stop.Token);
                    }
                    else if (m_Files.TryGetValue(hash, out string? path))
                    {
                        await using FileStream file = File.OpenRead(path);
                        BinaryPrimitives.WriteInt64LittleEndian(length, file.Length);
                        await stream.WriteAsync(length, m_Stop.Token);
                        await file.CopyToAsync(stream, m_Stop.Token);
                    }
                    else
                    {
                        BinaryPrimitives.WriteInt64LittleEndian(length, -1);
                        await stream.WriteAsync(length, m_Stop.Token);
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException or SocketException or ObjectDisposedException)
        {
            // The player left or the server stops.
        }
        finally
        {
            Interlocked.Decrement(ref m_Connections);
        }
    }
}

/// <summary>
/// Files received from servers, stored by checksum. Installed mods are used as well, so nothing is loaded twice.
/// Downloaded mods are only ever active on the server they came from.
/// </summary>
public sealed class ModCache
{
    private readonly string m_Folder;
    private readonly Dictionary<string, string> m_Installed = [];
    private readonly HashSet<string> m_Verified = [];
    private ModContent? m_Last;

    /// <param name="installed">Content that is already loaded, usually the installed mods.</param>
    public ModCache(string folder, ModContent? installed)
    {
        m_Folder = folder;
        m_Last = installed;
        if (installed is not null)
        {
            foreach ((string mod, ModFile file) in installed.TransferableFiles())
            {
                m_Installed[file.Sha256] = installed.Locate($"{mod}:{file.Path}");
            }
        }
    }

    internal ModContent? Find(string hash) => m_Last?.Hash == hash ? m_Last : null;

    internal string? Locate(ModFile file)
    {
        string cached = PathOf(file.Sha256);
        return m_Verified.Contains(file.Sha256) || IsIntact(cached, file) ? cached : m_Installed.GetValueOrDefault(file.Sha256);
    }

    private bool IsIntact(string path, ModFile file)
    {
        if (!File.Exists(path) || new FileInfo(path).Length != file.Size)
        {
            return false;
        }

        using FileStream stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)) == file.Sha256 && m_Verified.Add(file.Sha256);
    }

    /// <summary>Only the checksum is part of the name, so a server cannot influence where files are written.</summary>
    internal string PathOf(string sha256) => Path.Combine(m_Folder, sha256[..2], sha256);

    internal ModContent Load(IReadOnlyList<TransferMod> mods)
    {
        // Checked at every start and not only after the transfer: the same file could be used under another name.
        foreach ((string mod, ModFile file) in mods.SelectMany(mod => mod.Files.Select(file => (mod.Id, file))))
        {
            if (Locate(file) is string path && ModFileRules.CheckContent(file.Path, path) is string problem)
            {
                throw new ModException($"{mod}: '{file.Path}' was refused: {problem}");
            }
        }

        ModContent content = ModContent.Load(mods.Select(mod => new ModSource(
            mod.Id, mod.Files, file => Locate(file) ?? throw new ModException($"{mod.Id}: '{file.Path}' is missing"))));
        m_Last = content;
        return content;
    }
}

/// <summary>Client side: fetches what is missing, checks it and builds the content.</summary>
internal sealed class ModDownload : IDisposable
{
    private readonly CancellationTokenSource m_Stop = new();
    private readonly IPEndPoint m_Server;
    private readonly ulong m_Token;
    private readonly string m_ContentHash;
    private readonly ModCache m_Cache;
    private long m_Received;
    private long m_Total;

    public ModDownload(IPEndPoint server, ulong token, string contentHash, ModCache cache)
    {
        m_Server = server;
        m_Token = token;
        m_ContentHash = contentHash;
        m_Cache = cache;
        Result = Task.Run(RunAsync);
    }

    public Task<ModContent> Result { get; }
    public long ReceivedBytes => Interlocked.Read(ref m_Received);
    public long TotalBytes => Interlocked.Read(ref m_Total);
    public string CurrentMod { get; private set; } = "";

    public void Dispose() => m_Stop.Cancel();

    private async Task<ModContent> RunAsync()
    {
        using var client = new TcpClient(AddressFamily.InterNetwork);
        await client.ConnectAsync(m_Server, m_Stop.Token);
        NetworkStream stream = client.GetStream();
        long listSize = await RequestAsync(stream, new string('0', 64));
        if (listSize is < 0 or > TransferProtocol.MaxListSize)
        {
            throw new ModException("The server sent an invalid list of mods.");
        }

        byte[] list = new byte[listSize];
        await stream.ReadExactlyAsync(list, m_Stop.Token);
        List<TransferMod> mods = ReadList(list);
        var missing = mods.SelectMany(mod => mod.Files.Select(file => (Mod: mod.Id, File: file)))
            .Where(entry => m_Cache.Locate(entry.File) is null).DistinctBy(entry => entry.File.Sha256).ToList();
        Interlocked.Exchange(ref m_Total, missing.Sum(entry => entry.File.Size));
        foreach ((string mod, ModFile file) in missing)
        {
            CurrentMod = mod;
            await FetchAsync(stream, mod, file);
        }

        ModContent content = m_Cache.Load(mods);
        return content.Hash == m_ContentHash ? content : throw new ModException("The files of the server do not match its description.");
    }

    private static List<TransferMod> ReadList(byte[] json)
    {
        List<TransferMod>? mods;
        try
        {
            mods = JsonSerializer.Deserialize<List<TransferMod>>(json);
        }
        catch (JsonException)
        {
            mods = null;
        }

        if (mods is null || mods.Any(mod => mod?.Id is null || mod.Version is null || mod.Files is null || mod.Files.Any(file => file?.Path is null || file.Sha256 is null)))
        {
            throw new ModException("The server sent an invalid list of mods.");
        }

        string? problem = ModFileRules.CheckRemote(mods.SelectMany(mod => mod.Files.Select(file => (mod.Id, file))).ToList());
        return problem is null ? mods : throw new ModException($"The mods of this server were refused: {problem}");
    }

    private async Task FetchAsync(NetworkStream stream, string mod, ModFile file)
    {
        long size = await RequestAsync(stream, file.Sha256);
        if (size != file.Size)
        {
            throw new ModException($"{mod}: '{file.Path}' could not be loaded from the server");
        }

        string target = m_Cache.PathOf(file.Sha256);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        string temporary = $"{target}.{Guid.NewGuid():N}.part";
        try
        {
            using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            await using (FileStream output = File.Create(temporary))
            {
                byte[] buffer = new byte[1 << 16];
                for (long left = size; left > 0;)
                {
                    int count = await stream.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, left)), m_Stop.Token);
                    if (count == 0)
                    {
                        throw new EndOfStreamException();
                    }

                    hash.AppendData(buffer, 0, count);
                    await output.WriteAsync(buffer.AsMemory(0, count), m_Stop.Token);
                    left -= count;
                    Interlocked.Add(ref m_Received, count);
                }

                if (Convert.ToHexString(hash.GetHashAndReset()) != file.Sha256)
                {
                    throw new ModException($"{mod}: '{file.Path}' arrived damaged");
                }
            }

            File.Move(temporary, target, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private async Task<long> RequestAsync(NetworkStream stream, string sha256)
    {
        byte[] request = new byte[TransferProtocol.RequestSize];
        BinaryPrimitives.WriteUInt32LittleEndian(request, TransferProtocol.Magic);
        BinaryPrimitives.WriteUInt64LittleEndian(request.AsSpan(4), m_Token);
        Convert.FromHexString(sha256).CopyTo(request, 12);
        await stream.WriteAsync(request, m_Stop.Token);
        byte[] length = new byte[8];
        await stream.ReadExactlyAsync(length, m_Stop.Token);
        return BinaryPrimitives.ReadInt64LittleEndian(length);
    }
}
