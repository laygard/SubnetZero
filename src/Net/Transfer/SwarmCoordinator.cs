using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace SubnetZero.Net;

internal enum SwarmRequest : byte
{
    /// <summary>First message: own port for others (0 for none), whether a game is running here, and which blocks are already there.</summary>
    Join = 1,

    /// <summary>What should I load next?</summary>
    Want = 2,

    /// <summary>A block arrived, or it did not work with this source.</summary>
    Done = 3,

    /// <summary>Whether a game is running here. Also shows that this computer is still there.</summary>
    Status = 4,
}

internal enum SwarmAnswer : byte
{
    /// <summary>Nothing left to load.</summary>
    Complete = 0,

    /// <summary>Somebody else is just getting what is missing. Ask again in a moment.</summary>
    Wait = 1,
    FromHost = 2,
    FromPeer = 3,
}

/// <summary>What to load next and from where.</summary>
/// <param name="Peer">Number of the other computer, 0 for the host.</param>
internal readonly record struct Assignment(SwarmAnswer Answer, int Block = -1, int Peer = 0, IPAddress? Address = null, ushort Port = 0);

/// <summary>
/// Runs on the host and decides who loads which block from whom. The aim: the host sends every block only once,
/// the players pass it on among themselves. Whatever goes wrong between players, the host always steps in.
/// </summary>
internal sealed class SwarmCoordinator(IReadOnlyList<int> blockSizes)
{
    private const int MaxHostUploads = 12;
    private const int UploadsPerPeer = 4;
    private const int UploadsWhilePlaying = 1;
    private const int FailuresUntilUnreachable = 2;

    private static readonly TimeSpan m_SilenceLimit = TimeSpan.FromSeconds(20);

    private readonly Lock m_Lock = new();
    private readonly Dictionary<int, Peer> m_Peers = [];
    private readonly Random m_Random = new();
    private int m_LastPeer;
    private int m_HostUploads;

    /// <summary>Only participants know it. Players show it when they ask each other for blocks.</summary>
    public ulong Key { get; } = Protocol.RandomId();

    /// <summary>After waiting this long for others, the host sends a block itself.</summary>
    public double PatienceSeconds { get; init; } = 2;

    public int PeerCount
    {
        get
        {
            lock (m_Lock)
            {
                return m_Peers.Count;
            }
        }
    }

    /// <summary>The conversation with one player, until it ends.</summary>
    public async Task TalkAsync(NetworkStream stream, IPAddress address, CancellationToken stop)
    {
        int id = 0;
        try
        {
            while (true)
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
                timeout.CancelAfter(m_SilenceLimit);
                using BinaryReader message = await TransferProtocol.ReadFrameAsync(stream, timeout.Token);
                switch ((SwarmRequest)message.ReadByte())
                {
                    case SwarmRequest.Join when id == 0:
                        ushort port = message.ReadUInt16();
                        bool playing = message.ReadBoolean();
                        byte[] have = message.ReadBytes((blockSizes.Count + 7) / 8);
                        id = Join(address, port, playing, have);
                        await TransferProtocol.WriteFrameAsync(stream, writer => writer.Write(Key), stop);
                        break;
                    case SwarmRequest.Want when id != 0:
                        Assignment next = Assign(id);
                        await TransferProtocol.WriteFrameAsync(stream, writer =>
                        {
                            writer.Write((byte)next.Answer);
                            writer.Write(next.Block);
                            writer.Write(next.Peer);
                            writer.Write((next.Address ?? IPAddress.None).GetAddressBytes());
                            writer.Write(next.Port);
                        }, stop);
                        break;
                    case SwarmRequest.Done when id != 0:
                        Finish(id, message.ReadInt32(), message.ReadBoolean());
                        break;
                    case SwarmRequest.Status when id != 0:
                        SetPlaying(id, message.ReadBoolean());
                        break;
                    default:
                        return;
                }
            }
        }
        finally
        {
            Leave(id);
        }
    }

    public int Join(IPAddress address, ushort port, bool playing, byte[] have)
    {
        lock (m_Lock)
        {
            var peer = new Peer(++m_LastPeer, address, port, blockSizes.Count) { Playing = playing };
            for (int i = 0; i < blockSizes.Count && i / 8 < have.Length; i++)
            {
                peer.Has[i] = (have[i / 8] & (1 << (i % 8))) != 0;
            }

            m_Peers[peer.Id] = peer;
            return peer.Id;
        }
    }

    public void Leave(int id)
    {
        lock (m_Lock)
        {
            if (m_Peers.Remove(id, out Peer? peer))
            {
                foreach (int source in peer.Loading.Values)
                {
                    Release(source);
                }
            }
        }
    }

    public void SetPlaying(int id, bool playing)
    {
        lock (m_Lock)
        {
            if (m_Peers.TryGetValue(id, out Peer? peer))
            {
                peer.Playing = playing;
            }
        }
    }

    public void Finish(int id, int block, bool worked)
    {
        lock (m_Lock)
        {
            if (!m_Peers.TryGetValue(id, out Peer? peer) || !peer.Loading.Remove(block, out int source))
            {
                return;
            }

            Release(source);
            m_Peers.TryGetValue(source, out Peer? sender);
            if (worked)
            {
                peer.Has[block] = true;
                peer.WaitingSince = 0;
                sender?.Complaints.Clear();
            }
            else if (source != 0)
            {
                // Not asked again by this player. If others have the same trouble, it is the sender.
                peer.Avoids.Add(source);
                sender?.Complaints.Add(id);
            }
        }
    }

    public Assignment Assign(int id)
    {
        lock (m_Lock)
        {
            return m_Peers.TryGetValue(id, out Peer? peer) ? Assign(peer) : new Assignment(SwarmAnswer.Complete);
        }
    }

    private Assignment Assign(Peer peer)
    {
        List<Peer> senders = m_Peers.Values.Where(other => other != peer && CanSend(other, peer)).ToList();
        int best = -1;
        int bestOwners = int.MaxValue;
        Peer? bestSender = null;
        int untouched = 0;
        int newBlock = -1;
        bool missing = false;
        for (int block = 0; block < blockSizes.Count; block++)
        {
            if (peer.Has[block] || peer.Loading.ContainsKey(block))
            {
                missing |= !peer.Has[block];
                continue;
            }

            missing = true;
            int owners = 0;
            bool onTheWay = false;
            Peer? free = null;
            foreach (Peer other in senders)
            {
                if (other.Has[block])
                {
                    owners++;
                    if (other.Uploads < (other.Playing ? UploadsWhilePlaying : UploadsPerPeer)
                        && (free is null || (other.Playing, other.Uploads).CompareTo((free.Playing, free.Uploads)) < 0))
                    {
                        free = other;
                    }
                }
                else
                {
                    onTheWay |= other.Loading.ContainsKey(block);
                }
            }

            if (owners == 0 && !onTheWay)
            {
                // Everybody starts with another one, so that there is something to exchange. (Choice with equal chances.)
                newBlock = m_Random.Next(++untouched) == 0 ? block : newBlock;
            }
            else if (free is not null && owners < bestOwners)
            {
                (best, bestOwners, bestSender) = (block, owners, free);
            }
        }

        if (!missing)
        {
            return new Assignment(SwarmAnswer.Complete);
        }

        if (newBlock >= 0 && m_HostUploads < MaxHostUploads)
        {
            return FromHost(peer, newBlock);
        }

        if (bestSender is not null)
        {
            peer.WaitingSince = 0;
            peer.Loading[best] = bestSender.Id;
            bestSender.Uploads++;
            return new Assignment(SwarmAnswer.FromPeer, best, bestSender.Id, bestSender.Address, bestSender.Port);
        }

        // Others are just loading it, or all who have it are busy.
        long now = Stopwatch.GetTimestamp();
        peer.WaitingSince = peer.WaitingSince == 0 ? now : peer.WaitingSince;
        if (Stopwatch.GetElapsedTime(peer.WaitingSince, now).TotalSeconds > PatienceSeconds && m_HostUploads < MaxHostUploads)
        {
            int[] open = Enumerable.Range(0, blockSizes.Count).Where(block => !peer.Has[block] && !peer.Loading.ContainsKey(block)).ToArray();
            if (open.Length > 0)
            {
                return FromHost(peer, open[m_Random.Next(open.Length)]);
            }
        }

        return new Assignment(SwarmAnswer.Wait);
    }

    private Assignment FromHost(Peer peer, int block)
    {
        peer.WaitingSince = 0;
        peer.Loading[block] = 0;
        m_HostUploads++;
        return new Assignment(SwarmAnswer.FromHost, block);
    }

    private static bool CanSend(Peer sender, Peer receiver) => sender.Port != 0
        && sender.Complaints.Count < FailuresUntilUnreachable && !receiver.Avoids.Contains(sender.Id)
        // A player on the computer of the host is only visible there under this address.
        && (!IPAddress.IsLoopback(sender.Address) || IPAddress.IsLoopback(receiver.Address));

    private void Release(int source)
    {
        if (source == 0)
        {
            m_HostUploads--;
        }
        else if (m_Peers.TryGetValue(source, out Peer? sender))
        {
            sender.Uploads--;
        }
    }

    private sealed class Peer(int id, IPAddress address, ushort port, int blocks)
    {
        public readonly int Id = id;
        public readonly IPAddress Address = address;

        /// <summary>0 if this player does not pass anything on.</summary>
        public readonly ushort Port = port;

        public readonly bool[] Has = new bool[blocks];

        /// <summary>Blocks that are on their way to this player, and who sends them.</summary>
        public readonly Dictionary<int, int> Loading = [];

        /// <summary>Senders that did not work for this player.</summary>
        public readonly HashSet<int> Avoids = [];

        /// <summary>Players for whom this one did not work as a sender.</summary>
        public readonly HashSet<int> Complaints = [];

        public bool Playing;
        public int Uploads;
        public long WaitingSince;
    }
}
