using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Text.Json;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>Host side: gives the files of the active mods to players who have joined, and lets them pass the files on.</summary>
internal sealed class ModFileServer : IDisposable
{
    private readonly BlockServer m_Server;
    private readonly RateLimiter m_Limiter;

    public ModFileServer(ModContent content, int port, ConcurrentDictionary<ulong, bool> tokens, double megabytesPerSecond)
    {
        BlockPlan plan = BlockPlan.Create(content);
        Coordinator = new SwarmCoordinator(plan.Blocks.Select(block => block.Size).ToList());
        m_Limiter = new RateLimiter(megabytesPerSecond * 1e6);
        m_Server = new BlockServer(port, tokens.ContainsKey, hash => plan.ByHash.TryGetValue(hash, out Block? block)
            ? new BlockLocation(content.Locate($"{block.Mod}:{block.File.Path}"), block.Offset, block.Size) : null, m_Limiter)
        {
            List = JsonSerializer.SerializeToUtf8Bytes(plan.Mods),
            Talk = Coordinator.TalkAsync,
        };
    }

    public SwarmCoordinator Coordinator { get; }
    public long SentBytes => m_Server.SentBytes;

    /// <summary>0 for no limit.</summary>
    public double MegabytesPerSecond
    {
        set => m_Limiter.BytesPerSecond = value * 1e6;
    }

    public void Dispose() => m_Server.Dispose();
}
