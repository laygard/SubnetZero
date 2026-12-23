using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <param name="Share">Pass on to other players of the same server what is already here.</param>
/// <param name="MegabytesPerSecondWhilePlaying">Limit for passing on during a game.</param>
public sealed record TransferOptions(bool Share = true, double MegabytesPerSecondWhilePlaying = 1);

/// <summary>
/// Client side: fetches what is missing from the host and from other players, checks every block and builds the content.
/// Afterwards it stays and helps others until the player leaves the server.
/// </summary>
internal sealed class ModDownload : IDisposable
{
    private const int Workers = 4;
    private const int Attempts = 4;
    private const int HostFailures = 5;

    private static readonly TimeSpan m_ConnectLimit = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan m_PeerBlockLimit = TimeSpan.FromSeconds(12);
    private static readonly TimeSpan m_HostBlockLimit = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan m_WaitStep = TimeSpan.FromMilliseconds(40);
    private static readonly TimeSpan m_StatusStep = TimeSpan.FromSeconds(4);

    private readonly CancellationTokenSource m_Stop = new();
    private readonly IPEndPoint m_Server;
    private readonly ulong m_Token;
    private readonly string m_ContentHash;
    private readonly ModCache m_Cache;
    private readonly TransferOptions m_Options;
    private readonly RateLimiter m_Limiter = new(0);
    private readonly TaskCompletionSource<ModContent> m_Result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ConcurrentDictionary<string, BlockLocation> m_Available = new();
    private readonly ConcurrentDictionary<string, PartialFile> m_Partial = new();
    private readonly SemaphoreSlim m_TalkLock = new(1, 1);
    private BlockServer? m_Sharing;
    private ulong m_Key;
    private long m_Received;
    private long m_FromPlayers;
    private long m_Total;
    private long m_Began;
    private int m_HostFailures;
    private volatile bool m_Playing;

    /// <param name="loaded">Content that is already there. Then this only helps the others.</param>
    public ModDownload(IPEndPoint server, ulong token, string contentHash, ModCache cache, TransferOptions options, ModContent? loaded = null)
    {
        m_Server = server;
        m_Token = token;
        m_ContentHash = contentHash;
        m_Cache = cache;
        m_Options = options;
        if (loaded is not null)
        {
            m_Result.SetResult(loaded);
        }

        _ = Task.Run(RunAsync);
    }

    public Task<ModContent> Result => m_Result.Task;
    public long ReceivedBytes => Interlocked.Read(ref m_Received);
    public long TotalBytes => Interlocked.Read(ref m_Total);

    /// <summary>The part of the received bytes that did not come from the host.</summary>
    public long FromPlayersBytes => Interlocked.Read(ref m_FromPlayers);

    /// <summary>What was passed on to others.</summary>
    public long SharedBytes => m_Sharing?.SentBytes ?? 0;

    /// <summary>C# libraries this server wants to run here. All of them were installed and agreed to by the player.</summary>
    public IReadOnlyList<CSharpMod> Libraries { get; private set; } = [];

    /// <summary>Estimate from the speed so far, or null at the beginning.</summary>
    public double? SecondsLeft
    {
        get
        {
            double elapsed = Stopwatch.GetElapsedTime(Interlocked.Read(ref m_Began)).TotalSeconds;
            long received = ReceivedBytes;
            return m_Began == 0 || received <= 0 || elapsed < 1 ? null : elapsed * Math.Max(0, TotalBytes - received) / received;
        }
    }

    public string CurrentMod { get; private set; } = "";

    /// <summary>During a game only little is passed on.</summary>
    public bool Playing
    {
        set
        {
            m_Playing = value;
            m_Limiter.BytesPerSecond = value ? m_Options.MegabytesPerSecondWhilePlaying * 1e6 : 0;
        }
    }

    public void Dispose()
    {
        m_Stop.Cancel();
        m_Sharing?.Dispose();
    }

    private async Task RunAsync()
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                await TakePartAsync();
                return;
            }
            catch (Exception exception) when (exception is IOException or SocketException or OperationCanceledException or UnauthorizedAccessException or ModException or CSharpModMissingException or ObjectDisposedException)
            {
                bool again = exception is IOException or SocketException && attempt < Attempts && !m_Stop.IsCancellationRequested;
                if (m_Result.Task.IsCompleted || !again)
                {
                    // Too late to matter, or hopeless.
                    m_Result.TrySetException(exception);
                    _ = m_Result.Task.Exception;
                    return;
                }
            }
            finally
            {
                foreach (PartialFile file in m_Partial.Values)
                {
                    file.Dispose();
                }

                m_Partial.Clear();
            }

            // What has arrived so far is kept, so the next attempt continues there.
            await Task.Delay(300 * attempt);
        }
    }

    private async Task TakePartAsync()
    {
        using TcpClient client = await ConnectAsync(m_Server, m_Stop.Token);
        NetworkStream stream = client.GetStream();
        BlockPlan plan = BlockPlan.Build(await ReadListAsync(stream));
        if (!m_Result.Task.IsCompleted)
        {
            CheckLibraries(plan);
            CheckLimit(plan);
        }

        bool[] have = FindBlocks(plan);
        Interlocked.Exchange(ref m_Total, plan.Blocks.Where(block => !have[block.Number]).Sum(block => (long)block.Size));
        Interlocked.Exchange(ref m_Received, 0);
        Interlocked.Exchange(ref m_Began, Stopwatch.GetTimestamp());
        StartSharing();

        await stream.WriteAsync(TransferProtocol.CreateRequest(m_Token, TransferProtocol.TalkRequest), m_Stop.Token);
        await TransferProtocol.ReadLengthAsync(stream, m_Stop.Token);
        await TransferProtocol.WriteFrameAsync(stream, writer =>
        {
            writer.Write((byte)SwarmRequest.Join);
            writer.Write((ushort)(m_Sharing?.Port ?? 0));
            writer.Write(m_Playing);
            byte[] bits = new byte[(have.Length + 7) / 8];
            for (int i = 0; i < have.Length; i++)
            {
                bits[i / 8] |= (byte)(have[i] ? 1 << (i % 8) : 0);
            }

            writer.Write(bits);
        }, m_Stop.Token);
        using (BinaryReader answer = await TransferProtocol.ReadFrameAsync(stream, m_Stop.Token))
        {
            Volatile.Write(ref m_Key, answer.ReadUInt64());
        }

        using var status = CancellationTokenSource.CreateLinkedTokenSource(m_Stop.Token);
        Task reporting = ReportStatusAsync(stream, status.Token);
        if (have.Contains(false))
        {
            using var workers = CancellationTokenSource.CreateLinkedTokenSource(m_Stop.Token);
            List<Task> running = Enumerable.Range(0, Workers).Select(_ => WorkAsync(plan, stream, workers.Token)).ToList();
            try
            {
                while (running.Count > 0)
                {
                    Task done = await Task.WhenAny(running);
                    running.Remove(done);
                    await done;
                }
            }
            catch
            {
                await workers.CancelAsync();
                await Task.WhenAll(running).ContinueWith(_ => { }, TaskScheduler.Default);
                throw;
            }
        }

        if (!m_Result.Task.IsCompleted)
        {
            ModContent content = m_Cache.Load(plan.Mods);
            m_Result.TrySetResult(content.Hash == m_ContentHash ? content : throw new ModException("The files of the server do not match its description."));
        }

        await reporting;
    }

    /// <summary>Before anything is loaded: is something needed that only the player can install?</summary>
    private void CheckLibraries(BlockPlan plan)
    {
        if (plan.Mods.FirstOrDefault(mod => mod.Library is not null && !m_Cache.Libraries.ContainsKey(mod.Library.Sha256)) is TransferMod missing)
        {
            string checksum = new([.. (missing.Library!.Sha256 ?? "").Where(char.IsAsciiHexDigit).Take(64)]);
            throw new CSharpModMissingException(missing.Id, new([.. missing.Version.Where(letter => char.IsAsciiLetterOrDigit(letter) || letter is '.' or '-').Take(20)]), checksum);
        }

        Libraries = plan.Mods.Where(mod => mod.Library is not null).Select(mod => m_Cache.Libraries[mod.Library!.Sha256]).ToList();
    }

    private void CheckLimit(BlockPlan plan)
    {
        List<Block> open = plan.Files.Values.Select(blocks => blocks[0]).Where(block => m_Cache.Locate(block.File) is null).ToList();
        long missing = open.Sum(block => block.File.Size);
        if (m_Cache.MaxDownloadMegabytes > 0 && missing > (long)m_Cache.MaxDownloadMegabytes << 20)
        {
            string largest = open.GroupBy(block => block.Mod).MaxBy(mod => mod.Sum(block => block.File.Size))!.Key;
            throw new ModException($"{largest}: the mods of this server need {missing >> 20} MB, more than the limit of {m_Cache.MaxDownloadMegabytes} MB in your options");
        }
    }

    /// <summary>What is already on this computer, complete files as well as parts of an interrupted transfer.</summary>
    private bool[] FindBlocks(BlockPlan plan)
    {
        bool[] have = new bool[plan.Blocks.Count];
        foreach (IReadOnlyList<Block> blocks in plan.Files.Values)
        {
            ModFile file = blocks[0].File;
            if (m_Cache.Locate(file) is string path)
            {
                foreach (Block block in blocks)
                {
                    have[block.Number] = true;
                    m_Available[block.Sha256] = new BlockLocation(path, block.Offset, block.Size);
                }

                continue;
            }

            if (m_Result.Task.IsCompleted)
            {
                // Everything is loaded already, for example with another path. Then there is just less to pass on.
                continue;
            }

            if (blocks.Count == 1)
            {
                // Small files are only created once they are there.
                continue;
            }

            PartialFile partial = m_Partial[file.Sha256] = new PartialFile(m_Cache.PathOf(file.Sha256), blocks);
            foreach (Block block in partial.FindIntact())
            {
                have[block.Number] = true;
                m_Available[block.Sha256] = new BlockLocation(partial.Path, block.Offset, block.Size);
            }

            FinishFile(partial);
        }

        return have;
    }

    private void StartSharing()
    {
        if (!m_Options.Share || m_Sharing is not null)
        {
            return;
        }

        try
        {
            m_Sharing = new BlockServer(0, key => key != 0 && key == Volatile.Read(ref m_Key),
                hash => m_Available.TryGetValue(hash, out BlockLocation location) ? location : null, m_Limiter);
        }
        catch (SocketException)
        {
            // Not allowed on this computer. Loading works without it.
        }
    }

    private async Task ReportStatusAsync(NetworkStream stream, CancellationToken stop)
    {
        while (true)
        {
            await Task.Delay(m_StatusStep, stop);
            await m_TalkLock.WaitAsync(stop);
            try
            {
                await TransferProtocol.WriteFrameAsync(stream, writer =>
                {
                    writer.Write((byte)SwarmRequest.Status);
                    writer.Write(m_Playing);
                }, stop);
            }
            finally
            {
                m_TalkLock.Release();
            }
        }
    }

    private async Task WorkAsync(BlockPlan plan, NetworkStream talk, CancellationToken stop)
    {
        var connections = new Dictionary<IPEndPoint, TcpClient>();
        try
        {
            while (true)
            {
                Assignment next = await AskAsync(talk, stop);
                if (next.Answer == SwarmAnswer.Complete)
                {
                    return;
                }

                if (next.Answer == SwarmAnswer.Wait || next.Block < 0 || next.Block >= plan.Blocks.Count)
                {
                    await Task.Delay(m_WaitStep, stop);
                    continue;
                }

                Block block = plan.Blocks[next.Block];
                CurrentMod = block.Mod;
                bool worked = await TryFetchAsync(block, next, connections, stop);
                if (!worked && next.Peer == 0 && Interlocked.Increment(ref m_HostFailures) >= HostFailures)
                {
                    throw new ModException($"{block.Mod}: '{block.File.Path}' could not be loaded from the server");
                }

                await TellAsync(talk, writer =>
                {
                    writer.Write((byte)SwarmRequest.Done);
                    writer.Write(block.Number);
                    writer.Write(worked);
                }, stop);
            }
        }
        finally
        {
            foreach (TcpClient connection in connections.Values)
            {
                connection.Dispose();
            }
        }
    }

    private async Task<Assignment> AskAsync(NetworkStream talk, CancellationToken stop)
    {
        await m_TalkLock.WaitAsync(stop);
        try
        {
            await TransferProtocol.WriteFrameAsync(talk, writer => writer.Write((byte)SwarmRequest.Want), stop);
            using BinaryReader answer = await TransferProtocol.ReadFrameAsync(talk, stop);
            return new Assignment((SwarmAnswer)answer.ReadByte(), answer.ReadInt32(), answer.ReadInt32(), new IPAddress(answer.ReadBytes(4)), answer.ReadUInt16());
        }
        finally
        {
            m_TalkLock.Release();
        }
    }

    private async Task TellAsync(NetworkStream talk, Action<BinaryWriter> write, CancellationToken stop)
    {
        await m_TalkLock.WaitAsync(stop);
        try
        {
            await TransferProtocol.WriteFrameAsync(talk, write, stop);
        }
        finally
        {
            m_TalkLock.Release();
        }
    }

    /// <summary>Returns false if this source did not work or sent something wrong. Then the coordinator names another one.</summary>
    private async Task<bool> TryFetchAsync(Block block, Assignment source, Dictionary<IPEndPoint, TcpClient> connections, CancellationToken stop)
    {
        bool fromHost = source.Answer == SwarmAnswer.FromHost;
        IPEndPoint endPoint = fromHost ? m_Server : new IPEndPoint(source.Address!, source.Port);
        long counted = 0;
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
            limit.CancelAfter(fromHost ? m_HostBlockLimit : m_PeerBlockLimit);
            if (!connections.TryGetValue(endPoint, out TcpClient? connection))
            {
                connections[endPoint] = connection = await ConnectAsync(endPoint, limit.Token);
            }

            NetworkStream stream = connection.GetStream();
            await stream.WriteAsync(TransferProtocol.CreateRequest(fromHost ? m_Token : Volatile.Read(ref m_Key), block.Sha256), limit.Token);
            if (await TransferProtocol.ReadLengthAsync(stream, limit.Token) != block.Size)
            {
                throw new IOException("refused");
            }

            byte[] data = new byte[block.Size];
            while (counted < data.Length)
            {
                int count = await stream.ReadAsync(data.AsMemory((int)counted), limit.Token);
                if (count == 0)
                {
                    throw new EndOfStreamException();
                }

                counted += count;
                Interlocked.Add(ref m_Received, count);
            }

            if (Convert.ToHexString(SHA256.HashData(data)) != block.Sha256)
            {
                throw new IOException("damaged");
            }

            Store(block, data);
            Interlocked.Add(ref m_FromPlayers, fromHost ? 0 : data.Length);
            Interlocked.Exchange(ref m_HostFailures, 0);
            return true;
        }
        catch (Exception exception) when (exception is IOException or SocketException or ObjectDisposedException || (exception is OperationCanceledException && !stop.IsCancellationRequested))
        {
            Interlocked.Add(ref m_Received, -counted);
            if (connections.Remove(endPoint, out TcpClient? broken))
            {
                broken.Dispose();
            }

            return false;
        }
    }

    private void Store(Block block, byte[] data)
    {
        PartialFile file = m_Partial.TryGetValue(block.File.Sha256, out PartialFile? known) ? known
            : m_Partial[block.File.Sha256] = new PartialFile(m_Cache.PathOf(block.File.Sha256), [block]);
        file.Write(block, data);
        m_Available[block.Sha256] = new BlockLocation(file.Path, block.Offset, block.Size);
        FinishFile(file);
    }

    private void FinishFile(PartialFile file)
    {
        if (!file.TryFinish())
        {
            return;
        }

        m_Cache.MarkVerified(file.Blocks[0].File.Sha256);
        foreach (Block block in file.Blocks)
        {
            m_Available[block.Sha256] = new BlockLocation(file.Target, block.Offset, block.Size);
        }
    }

    private async Task<List<TransferMod>> ReadListAsync(NetworkStream stream)
    {
        await stream.WriteAsync(TransferProtocol.CreateRequest(m_Token, TransferProtocol.ListRequest), m_Stop.Token);
        long size = await TransferProtocol.ReadLengthAsync(stream, m_Stop.Token);
        if (size is < 0 or > TransferProtocol.MaxListSize)
        {
            throw new ModException("The server sent an invalid list of mods.");
        }

        byte[] json = new byte[size];
        await stream.ReadExactlyAsync(json, m_Stop.Token);
        List<TransferMod>? mods;
        try
        {
            mods = JsonSerializer.Deserialize<List<TransferMod>>(json);
        }
        catch (JsonException)
        {
            mods = null;
        }

        if (mods is null || mods.Any(mod => mod?.Id is null || mod.Version is null || mod.Files is null || mod.Blocks is null || mod.Blocks.Values.Any(blocks => blocks is null)
            || mod.Files.Any(file => file?.Path is null || file.Sha256 is null)))
        {
            throw new ModException("The server sent an invalid list of mods.");
        }

        string? problem = ModFileRules.CheckRemote(mods.SelectMany(mod => mod.Files.Select(file => (mod.Id, file))).ToList());
        return problem is null ? mods : throw new ModException($"The mods of this server were refused: {problem}");
    }

    private static async Task<TcpClient> ConnectAsync(IPEndPoint endPoint, CancellationToken stop)
    {
        var client = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true };
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
            limit.CancelAfter(m_ConnectLimit);
            await client.ConnectAsync(endPoint, limit.Token);
            return client;
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
            client.Dispose();
            throw new IOException("no answer");
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    /// <summary>A file that is being put together. After an interruption the next attempt finds the intact blocks again.</summary>
    private sealed class PartialFile : IDisposable
    {
        private readonly Lock m_Lock = new();
        private readonly HashSet<int> m_Missing;
        private readonly FileStream? m_Mine;
        private SafeFileHandle? m_File;

        public PartialFile(string target, IReadOnlyList<Block> blocks)
        {
            Target = target;
            Blocks = blocks;
            m_Missing = blocks.Select(block => block.Number).ToHashSet();
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
            try
            {
                m_Mine = new FileStream($"{target}.lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
                Path = $"{target}.part";
            }
            catch (IOException)
            {
                // A second game on this computer loads the same file. Both simply do it.
                Path = $"{target}.{Guid.NewGuid():N}.part";
            }

            m_File = File.OpenHandle(Path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
            long size = blocks[0].File.Size;
            if (RandomAccess.GetLength(m_File) != size)
            {
                RandomAccess.SetLength(m_File, size);
            }
        }

        public string Target { get; }
        public string Path { get; }
        public IReadOnlyList<Block> Blocks { get; }

        public List<Block> FindIntact()
        {
            var intact = new List<Block>();
            byte[] buffer = new byte[BlockPlan.BlockSize];
            foreach (Block block in Blocks)
            {
                Span<byte> data = buffer.AsSpan(0, block.Size);
                if (RandomAccess.Read(m_File!, data, block.Offset) == block.Size && Convert.ToHexString(SHA256.HashData(data)) == block.Sha256)
                {
                    intact.Add(block);
                    m_Missing.Remove(block.Number);
                }
            }

            return intact;
        }

        public void Write(Block block, byte[] data)
        {
            RandomAccess.Write(m_File ?? throw new IOException("closed"), data, block.Offset);
            lock (m_Lock)
            {
                m_Missing.Remove(block.Number);
            }
        }

        /// <summary>Gives the file its final name once nothing is missing. True exactly once.</summary>
        public bool TryFinish()
        {
            lock (m_Lock)
            {
                if (m_Missing.Count > 0 || m_File is null)
                {
                    return false;
                }

                m_File.Dispose();
                m_File = null;
            }

            File.Move(Path, Target, overwrite: true);
            m_Mine?.Dispose();
            return true;
        }

        public void Dispose()
        {
            lock (m_Lock)
            {
                m_File?.Dispose();
                m_File = null;
            }

            if (m_Mine is null && File.Exists(Path))
            {
                File.Delete(Path);
            }

            m_Mine?.Dispose();
        }
    }
}
