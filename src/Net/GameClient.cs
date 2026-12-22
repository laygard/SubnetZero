using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Net;

public enum ClientStatus
{
    Connecting,
    Connected,
    Disconnected,
}

public enum DisconnectReason
{
    None,
    NoAnswer,
    ConnectionLost,
    ServerClosed,
    WrongVersion,
    WrongPassword,
    ServerFull,
    InvalidName,
    MapMismatch,
    Left,
}

/// <summary>
/// The player's side of the connection: sends inputs, predicts the own movement,
/// corrects it when the server disagrees and smooths the movement of others.
/// </summary>
public sealed class GameClient : IDisposable
{
    private const double RetrySeconds = 0.25;
    private const double ConnectTimeoutSeconds = 5;
    private const double ConnectionTimeoutSeconds = 5;
    private const int InputsPerPacket = 6;
    private const int MaxPendingInputs = 256;
    private const uint ShotMemory = 1000;
    private const float SnapDistance = 2f;
    private const float CorrectionDecayPerSecond = 12f;

    private readonly IDatagramSocket m_Socket;
    private readonly IPEndPoint m_ServerEndPoint;
    private readonly string m_Name;
    private readonly string m_Password;
    private readonly ulong m_ClientId = Protocol.RandomId();
    private readonly long m_Started = Stopwatch.GetTimestamp();
    private readonly PacketWriter m_Writer = new();
    private readonly byte[] m_Buffer = new byte[Protocol.MaxPacketSize];
    private readonly List<PlayerInput> m_PendingInputs = [];
    private readonly Dictionary<ushort, RemotePlayer> m_Remotes = [];
    private readonly Queue<ShotEvent> m_Shots = new();
    private readonly Dictionary<ushort, RosterEntry[]> m_RosterParts = [];
    private SessionInfo? m_Session;
    private GameMap? m_Map;
    private byte[]? m_Nonce;
    private PlayerState m_State;
    private Vector3 m_PreviousPosition;
    private Vector3 m_Correction;
    private double m_LastSend = double.NegativeInfinity;
    private double m_LastHeard;
    private double m_TickOffset;
    private bool m_HasTickOffset;
    private uint m_Sequence;
    private uint m_NewestSnapshot;
    private readonly HashSet<uint> m_SeenShots = [];
    private uint m_NewestShotId;
    private uint m_RosterTick;
    private uint m_Life;

    public GameClient(IPEndPoint server, string playerName, string password, IDatagramSocket? socket = null)
    {
        m_ServerEndPoint = server;
        m_Name = TextRules.Clean(playerName, TextRules.MaxPlayerNameLength);
        m_Password = password;
        m_Socket = socket ?? new UdpDatagramSocket(IPAddress.Any, 0);
    }

    public ClientStatus Status { get; private set; }
    public DisconnectReason Reason { get; private set; }
    public SessionInfo Session => m_Session ?? throw new InvalidOperationException("Not connected yet.");
    public GameMap Map => m_Map ?? throw new InvalidOperationException("Not connected yet.");
    public PlayerState State => m_State;
    public int Health { get; private set; }
    public bool Alive { get; private set; }
    public double PingMilliseconds { get; private set; }

    /// <summary>Changes with every respawn. The view should then turn to <see cref="SpawnYaw"/>.</summary>
    public uint Life => m_Life;

    public float SpawnYaw { get; private set; }
    public float TickSeconds => 1f / Session.TickRate;
    public IReadOnlyList<RosterEntry> Roster { get; private set; } = [];

    /// <summary>Largest correction the server ever made to the predicted position, in meters. For tests and diagnostics.</summary>
    public float LargestCorrection { get; private set; }

    /// <summary>How far other players are shown in the past, so that there are always two snapshots to blend.</summary>
    private double InterpolationTicks => Session.SnapshotEveryTicks + 1.0;

    private double Now => Stopwatch.GetElapsedTime(m_Started).TotalSeconds;

    /// <summary>Receives packets and keeps the connection attempt going. Call every frame.</summary>
    public void Poll()
    {
        int size;
        while (Status != ClientStatus.Disconnected && (size = m_Socket.Receive(m_Buffer, out IPEndPoint sender)) > 0)
        {
            if (sender.Equals(m_ServerEndPoint))
            {
                OnPacket(m_Buffer.AsSpan(0, size));
            }
        }

        if (Status == ClientStatus.Connecting)
        {
            if (Now > ConnectTimeoutSeconds)
            {
                Disconnect(DisconnectReason.NoAnswer);
            }
            else if (Now - m_LastSend >= RetrySeconds)
            {
                SendHandshake();
            }
        }
        else if (Status == ClientStatus.Connected && Now - m_LastHeard > ConnectionTimeoutSeconds)
        {
            Disconnect(DisconnectReason.ConnectionLost);
        }
    }

    /// <summary>
    /// Advances the own player by one tick. Call <see cref="SessionInfo.TickRate"/> times per second.
    /// Returns a predicted shot for immediate feedback; damage is decided by the server.
    /// </summary>
    public ShotEvent? Tick(InputButtons buttons, float yaw, float pitch)
    {
        if (Status != ClientStatus.Connected)
        {
            return null;
        }

        PlayerInput input = new PlayerInput(++m_Sequence, buttons, yaw, pitch, ViewTick()).Normalized();
        m_PendingInputs.Add(input);
        if (m_PendingInputs.Count > MaxPendingInputs)
        {
            m_PendingInputs.RemoveAt(0);
        }

        SendInputs();
        m_PreviousPosition = m_State.Position;
        return Alive && Predict(input) ? TracePredictedShot() : null;
    }

    /// <summary>Position for drawing the own player.</summary>
    /// <param name="alpha">Progress from the last tick to the next one, 0 to 1.</param>
    public Vector3 GetRenderPosition(float alpha) => Vector3.Lerp(m_PreviousPosition, m_State.Position, alpha) + m_Correction;

    /// <summary>Lets a server correction fade out instead of jumping. Call every frame.</summary>
    public void SmoothCorrection(float deltaSeconds) =>
        m_Correction *= MathF.Exp(-CorrectionDecayPerSecond * deltaSeconds);

    /// <summary>The other players at the moment that is currently shown on screen.</summary>
    public IReadOnlyList<PlayerSnapshot> GetRemotePlayers()
    {
        double viewTick = ViewTick();
        return m_Remotes.Values.Select(remote => remote.At(viewTick)).ToList();
    }

    public bool TryGetShot(out ShotEvent shot) => m_Shots.TryDequeue(out shot);

    public void Dispose()
    {
        if (Status == ClientStatus.Connected)
        {
            for (int i = 0; i < 3; i++)
            {
                m_Socket.Send(m_Writer.Begin(PacketType.Leave).ULong(Session.Token).Data, m_ServerEndPoint);
            }

            Disconnect(DisconnectReason.Left);
        }

        m_Socket.Dispose();
    }

    private bool Predict(in PlayerInput input)
    {
        PlayerMovement.Step(ref m_State, input, Map, Session.Movement, TickSeconds);
        if (!input.Buttons.HasFlag(InputButtons.Fire) || m_State.FireCooldownTicks != 0)
        {
            return false;
        }

        m_State.FireCooldownTicks = Session.FireIntervalTicks;
        return true;
    }

    private ShotEvent TracePredictedShot()
    {
        IEnumerable<PlayerPose> targets = GetRemotePlayers().Where(player => player.Alive)
            .Select(player => new PlayerPose(player.PlayerId, player.Position, player.Crouching));
        ShotResult result = HitTest.Trace(Map, m_State.EyePosition, m_State.LookDirection, Session.WeaponRange, targets);
        return new ShotEvent(0, Session.PlayerId, m_State.EyePosition, result.End, result.PlayerId, result.Zone, false);
    }

    private double ViewTick() => Math.Max(0, (Now * Session.TickRate) + m_TickOffset - InterpolationTicks);

    private void SendHandshake()
    {
        m_LastSend = Now;
        if (m_Nonce is null)
        {
            m_Writer.Begin(PacketType.Hello).UShort(Protocol.Version).ULong(m_ClientId);
        }
        else
        {
            m_Writer.Begin(PacketType.Connect).ULong(m_ClientId).Bytes(Protocol.PasswordProof(m_Password, m_Nonce)).Text(m_Name);
        }

        m_Socket.Send(m_Writer.Data, m_ServerEndPoint);
    }

    private void SendInputs()
    {
        int count = Math.Min(InputsPerPacket, m_PendingInputs.Count);
        int first = m_PendingInputs.Count - count;
        m_Writer.Begin(PacketType.Input).ULong(Session.Token)
            .UInt((uint)(Now * 1000)).UShort((ushort)Math.Clamp(PingMilliseconds, 0, ushort.MaxValue))
            .UInt(m_PendingInputs[first].Sequence).Byte((byte)count);
        for (int i = first; i < m_PendingInputs.Count; i++)
        {
            MessageFormat.Write(m_Writer, m_PendingInputs[i]);
        }

        m_Socket.Send(m_Writer.Data, m_ServerEndPoint);
    }

    private void OnPacket(ReadOnlySpan<byte> data)
    {
        var reader = new PacketReader(data);
        if (!reader.TryReadHeader(out PacketType type))
        {
            return;
        }

        if (Status == ClientStatus.Connecting)
        {
            OnHandshakePacket(type, ref reader);
            return;
        }

        m_LastHeard = Now;
        switch (type)
        {
            case PacketType.Snapshot:
                OnSnapshot(ref reader);
                break;
            case PacketType.Roster:
                OnRoster(ref reader);
                break;
            case PacketType.ServerClosing:
                Disconnect(DisconnectReason.ServerClosed);
                break;
        }
    }

    private void OnHandshakePacket(PacketType type, ref PacketReader reader)
    {
        if (type is not (PacketType.Challenge or PacketType.Accepted or PacketType.Rejected) || reader.ULong() != m_ClientId)
        {
            return;
        }

        switch (type)
        {
            case PacketType.Challenge:
                byte[] nonce = reader.Bytes(Protocol.NonceSize);
                if (!reader.Failed)
                {
                    m_Nonce = nonce;
                    SendHandshake();
                }

                break;
            case PacketType.Rejected:
                Disconnect((RejectReason)reader.Byte() switch
                {
                    RejectReason.WrongPassword => DisconnectReason.WrongPassword,
                    RejectReason.ServerFull => DisconnectReason.ServerFull,
                    RejectReason.InvalidName => DisconnectReason.InvalidName,
                    _ => DisconnectReason.WrongVersion,
                });
                break;
            case PacketType.Accepted:
                SessionInfo session = MessageFormat.ReadSession(ref reader);
                if (!reader.Failed && session.TickRate > 0 && session.SnapshotEveryTicks > 0)
                {
                    OnAccepted(session);
                }

                break;
        }
    }

    private void OnAccepted(SessionInfo session)
    {
        try
        {
            m_Map = GameMap.LoadBuiltIn(session.MapId);
        }
        catch (System.IO.FileNotFoundException)
        {
            Disconnect(DisconnectReason.MapMismatch);
            return;
        }

        if (m_Map.Hash != session.MapHash)
        {
            Disconnect(DisconnectReason.MapMismatch);
            return;
        }

        m_Session = session;
        m_LastHeard = Now;
        Status = ClientStatus.Connected;
    }

    private void OnSnapshot(ref PacketReader reader)
    {
        uint tick = reader.UInt();
        uint lastInput = reader.UInt();
        uint echoedTime = reader.UInt();
        ushort heldMilliseconds = reader.UShort();
        int health = reader.Int();
        bool alive = reader.Bool();
        uint life = reader.UInt();
        float spawnYaw = reader.Float();
        PlayerState serverState = MessageFormat.ReadState(ref reader);
        int playerCount = reader.Byte();
        int shotCount = reader.Byte();
        if (reader.Failed)
        {
            return;
        }

        UpdateClock(tick, echoedTime, heldMilliseconds);
        for (int i = 0; i < playerCount; i++)
        {
            PlayerSnapshot player = MessageFormat.ReadPlayer(ref reader);
            if (reader.Failed)
            {
                return;
            }

            if (!m_Remotes.TryGetValue(player.PlayerId, out RemotePlayer? remote))
            {
                m_Remotes[player.PlayerId] = remote = new RemotePlayer();
            }

            remote.Add(tick, player);
        }

        for (int i = 0; i < shotCount; i++)
        {
            ShotEvent shot = MessageFormat.ReadShot(ref reader);
            // Every shot arrives several times in case a packet is lost.
            if (!reader.Failed && shot.EventId + ShotMemory > m_NewestShotId && m_SeenShots.Add(shot.EventId))
            {
                m_NewestShotId = Math.Max(m_NewestShotId, shot.EventId);
                m_Shots.Enqueue(shot);
            }
        }

        if (m_SeenShots.Count > ShotMemory * 2)
        {
            m_SeenShots.RemoveWhere(id => id + ShotMemory <= m_NewestShotId);
        }

        if (tick <= m_NewestSnapshot)
        {
            return;
        }

        m_NewestSnapshot = tick;
        foreach (ushort gone in m_Remotes.Where(pair => pair.Value.NewestTick + (uint)Session.TickRate < tick).Select(pair => pair.Key).ToList())
        {
            m_Remotes.Remove(gone);
        }

        Health = health;
        Alive = alive;
        SpawnYaw = spawnYaw;
        Reconcile(serverState, lastInput, life);
    }

    /// <summary>Takes the server's result and replays the inputs it has not seen yet.</summary>
    private void Reconcile(in PlayerState serverState, uint lastInput, uint life)
    {
        m_PendingInputs.RemoveAll(input => input.Sequence <= lastInput);
        Vector3 predicted = m_State.Position;
        m_State = serverState;
        if (Alive)
        {
            foreach (PlayerInput input in m_PendingInputs)
            {
                Predict(input);
            }
        }

        Vector3 difference = predicted - m_State.Position;
        if (life != m_Life || difference.Length() > SnapDistance)
        {
            // New life or teleport: show it immediately.
            m_Life = life;
            m_Correction = Vector3.Zero;
            m_PreviousPosition = m_State.Position;
            return;
        }

        LargestCorrection = MathF.Max(LargestCorrection, difference.Length());
        m_PreviousPosition -= difference;
        m_Correction += difference;
    }

    private void UpdateClock(uint tick, uint echoedTime, ushort heldMilliseconds)
    {
        double sample = tick - (Now * Session.TickRate);
        if (!m_HasTickOffset || Math.Abs(sample - m_TickOffset) > Session.TickRate / 4.0)
        {
            m_TickOffset = sample;
            m_HasTickOffset = true;
        }
        else
        {
            m_TickOffset += (sample - m_TickOffset) * 0.05;
        }

        if (echoedTime != 0)
        {
            double ping = Math.Max(0, (Now * 1000) - echoedTime - heldMilliseconds);
            PingMilliseconds = PingMilliseconds == 0 ? ping : (PingMilliseconds * 0.9) + (ping * 0.1);
        }
    }

    private void OnRoster(ref PacketReader reader)
    {
        uint tick = reader.UInt();
        ushort part = reader.UShort();
        ushort parts = reader.UShort();
        var entries = new RosterEntry[reader.Byte()];
        for (int i = 0; i < entries.Length; i++)
        {
            entries[i] = new RosterEntry(
                reader.UShort(), TextRules.Clean(reader.Text(), TextRules.MaxPlayerNameLength + 8), reader.UShort(), reader.UShort(), reader.UShort());
        }

        if (reader.Failed || tick < m_RosterTick)
        {
            return;
        }

        if (tick > m_RosterTick)
        {
            m_RosterTick = tick;
            m_RosterParts.Clear();
        }

        m_RosterParts[part] = entries;
        if (m_RosterParts.Count == parts)
        {
            Roster = m_RosterParts.OrderBy(pair => pair.Key).SelectMany(pair => pair.Value).ToList();
        }
    }

    private void Disconnect(DisconnectReason reason)
    {
        Status = ClientStatus.Disconnected;
        Reason = reason;
    }

    /// <summary>Recent snapshots of one other player.</summary>
    private sealed class RemotePlayer
    {
        private const int Capacity = 32;
        private const float TeleportDistance = 3f;

        private readonly List<(uint Tick, PlayerSnapshot Snapshot)> m_Snapshots = [];

        public uint NewestTick => m_Snapshots[^1].Tick;

        public void Add(uint tick, in PlayerSnapshot snapshot)
        {
            int index = m_Snapshots.Count;
            while (index > 0 && m_Snapshots[index - 1].Tick >= tick)
            {
                if (m_Snapshots[index - 1].Tick == tick)
                {
                    return;
                }

                index--;
            }

            m_Snapshots.Insert(index, (tick, snapshot));
            if (m_Snapshots.Count > Capacity)
            {
                m_Snapshots.RemoveAt(0);
            }
        }

        public PlayerSnapshot At(double viewTick)
        {
            for (int i = m_Snapshots.Count - 1; i >= 0; i--)
            {
                (uint tick, PlayerSnapshot earlier) = m_Snapshots[i];
                if (tick > viewTick)
                {
                    continue;
                }

                if (i == m_Snapshots.Count - 1)
                {
                    return earlier;
                }

                (uint nextTick, PlayerSnapshot later) = m_Snapshots[i + 1];
                if (earlier.Alive != later.Alive || Vector3.Distance(earlier.Position, later.Position) > TeleportDistance)
                {
                    return earlier;
                }

                float blend = (float)((viewTick - tick) / (nextTick - tick));
                return earlier with
                {
                    Position = Vector3.Lerp(earlier.Position, later.Position, blend),
                    Yaw = earlier.Yaw + (MathF.IEEERemainder(later.Yaw - earlier.Yaw, MathF.Tau) * blend),
                    Pitch = earlier.Pitch + ((later.Pitch - earlier.Pitch) * blend),
                };
            }

            return m_Snapshots[0].Snapshot;
        }
    }
}
