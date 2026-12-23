using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <summary>
/// The authoritative match. Has no knowledge of graphics, sound or input devices, so the same code
/// runs inside the game when a player hosts and in the dedicated server.
/// Not thread safe: all calls must come from the same thread (see <see cref="ServerHost"/>).
/// </summary>
public sealed class GameServer : IDisposable
{
    private const double SessionTimeoutSeconds = 5;
    private const double HandshakeTimeoutSeconds = 10;
    private const int MaxPendingHandshakes = 256;
    private const int MaxPacketsPerTick = 20000;
    private const int EventRepeats = 3;
    private const double LoadoutChangeSeconds = 8;
    private const int SpawnChoices = 3;
    private const float KillHeight = -20f;

    private readonly IDatagramSocket m_Socket;
    private readonly LanGuard m_Guard;
    private readonly GameMap m_Map;
    private readonly PacketWriter m_Writer = new();
    private readonly byte[] m_Buffer = new byte[Protocol.MaxPacketSize];
    private readonly Dictionary<IPEndPoint, Handshake> m_Handshakes = [];
    private readonly Dictionary<IPEndPoint, Session> m_Sessions = [];
    private readonly Queue<HistoryFrame> m_History = new();
    private readonly List<(GameEvent Event, int SendsLeft)> m_Events = [];
    private readonly WeaponCatalog m_Weapons = WeaponCatalog.BuiltIn;
    private readonly Random m_Random = new();
    private readonly int[] m_TeamKills = new int[3];
    private readonly ulong m_InstanceId = Protocol.RandomId();
    private readonly float m_TickSeconds;
    private readonly int m_HistoryTicks;
    private uint m_NextEventId = 1;
    private ushort m_LastPlayerId;
    private MatchPhase m_Phase;
    private uint m_PhaseStart;
    private ushort m_Winner;
    private bool m_RosterChanged;

    public GameServer(GameSettings settings, IDatagramSocket socket, LanGuard? guard = null)
    {
        Settings = settings.Sanitized();
        m_Socket = socket;
        m_Guard = guard ?? new LanGuard();
        m_Map = GameMap.LoadBuiltIn(Settings.MapId);
        m_TickSeconds = 1f / Settings.TickRate;
        m_HistoryTicks = (int)MathF.Ceiling(Settings.MaxRewindSeconds * Settings.TickRate) + 2;
    }

    public GameSettings Settings { get; }
    public uint Tick { get; private set; }
    public int PlayerCount => m_Sessions.Count;
    public int Port => m_Socket.LocalPort;
    public long BytesSent { get; private set; }

    /// <summary>Packets dropped because their sender is not on the LAN.</summary>
    public long RejectedForeignPackets { get; private set; }

    public ServerAdvertisement Describe() => new(
        m_InstanceId, Protocol.Version, Protocol.GameVersion, Port, Settings.ServerName,
        Settings.ModeId, Settings.MapId, PlayerCount, Settings.MaxPlayers, Settings.Password.Length > 0);

    public void Step()
    {
        Tick++;
        ReceiveAll();
        UpdateMatch();
        foreach (Session session in m_Sessions.Values)
        {
            Simulate(session);
        }

        RecordHistory();
        DropSilentSessions();
        if (Tick % (uint)Settings.SnapshotEveryTicks == 0)
        {
            SendSnapshots();
        }

        if (m_RosterChanged || Tick % (uint)Settings.TickRate == 0)
        {
            SendRoster();
            m_RosterChanged = false;
        }
    }

    public IReadOnlyList<RosterEntry> GetRoster() => m_Sessions.Values
        .Select(session => new RosterEntry(session.PlayerId, session.Name, session.Team, session.Kills, session.Deaths, session.Ping))
        .ToList();

    public void Dispose()
    {
        m_Writer.Begin(PacketType.ServerClosing);
        // Repeated, because there is nobody left to resend it later.
        for (int i = 0; i < 3; i++)
        {
            foreach (Session session in m_Sessions.Values)
            {
                m_Socket.Send(m_Writer.Data, session.EndPoint);
            }
        }

        m_Socket.Dispose();
    }

    private void ReceiveAll()
    {
        for (int i = 0; i < MaxPacketsPerTick; i++)
        {
            int size = m_Socket.Receive(m_Buffer, out IPEndPoint sender);
            if (size == 0)
            {
                return;
            }

            if (!m_Guard.IsAllowed(sender.Address))
            {
                RejectedForeignPackets++;
                continue;
            }

            var reader = new PacketReader(m_Buffer.AsSpan(0, size));
            if (!reader.TryReadHeader(out PacketType type))
            {
                continue;
            }

            switch (type)
            {
                case PacketType.Hello:
                    OnHello(ref reader, sender);
                    break;
                case PacketType.Connect:
                    OnConnect(ref reader, sender);
                    break;
                case PacketType.Input:
                    OnInput(ref reader, sender);
                    break;
                case PacketType.Leave:
                    if (FindSession(ref reader, sender) is Session leaving)
                    {
                        Remove(leaving);
                    }

                    break;
            }
        }
    }

    private void OnHello(ref PacketReader reader, IPEndPoint sender)
    {
        ushort version = reader.UShort();
        ulong clientId = reader.ULong();
        if (reader.Failed)
        {
            return;
        }

        if (version != Protocol.Version)
        {
            Reject(sender, clientId, RejectReason.WrongVersion);
            return;
        }

        if (!m_Handshakes.TryGetValue(sender, out Handshake? handshake) || handshake.ClientId != clientId)
        {
            RemoveOldHandshakes();
            if (m_Handshakes.Count >= MaxPendingHandshakes)
            {
                return;
            }

            handshake = new Handshake(clientId, RandomNumberGenerator.GetBytes(Protocol.NonceSize), Stopwatch.GetTimestamp());
            m_Handshakes[sender] = handshake;
        }

        Send(m_Writer.Begin(PacketType.Challenge).ULong(clientId).Bytes(handshake.Nonce), sender);
    }

    private void OnConnect(ref PacketReader reader, IPEndPoint sender)
    {
        ulong clientId = reader.ULong();
        byte[] proof = reader.Bytes(Protocol.ProofSize);
        string name = TextRules.Clean(reader.Text(), TextRules.MaxPlayerNameLength);
        if (reader.Failed)
        {
            return;
        }

        if (m_Sessions.TryGetValue(sender, out Session? existing) && existing.ClientId == clientId)
        {
            // Our answer got lost, the client asks again.
            SendAccepted(existing);
            return;
        }

        if (!m_Handshakes.TryGetValue(sender, out Handshake? handshake) || handshake.ClientId != clientId)
        {
            return;
        }

        RejectReason reason = CheckJoin(handshake, proof, name);
        // A nonce is only good for one attempt, otherwise passwords could be guessed at full speed.
        m_Handshakes.Remove(sender);
        if (reason != RejectReason.None)
        {
            Reject(sender, clientId, reason);
            return;
        }

        if (existing is not null)
        {
            Remove(existing);
        }

        var session = new Session(sender, clientId, Protocol.RandomId(), NextPlayerId(), UniqueName(name));
        session.Team = Settings.HasTeams ? SmallerTeam() : (byte)0;
        Spawn(session);
        m_Sessions[sender] = session;
        m_RosterChanged = true;
        SendAccepted(session);
    }

    private RejectReason CheckJoin(Handshake handshake, byte[] proof, string name)
    {
        if (!CryptographicOperations.FixedTimeEquals(proof, Protocol.PasswordProof(Settings.Password, handshake.Nonce)))
        {
            return RejectReason.WrongPassword;
        }

        if (name.Length == 0)
        {
            return RejectReason.InvalidName;
        }

        return PlayerCount >= Settings.MaxPlayers ? RejectReason.ServerFull : RejectReason.None;
    }

    private void OnInput(ref PacketReader reader, IPEndPoint sender)
    {
        if (FindSession(ref reader, sender) is not Session session)
        {
            return;
        }

        uint clientTime = reader.UInt();
        ushort ping = reader.UShort();
        byte primary = reader.Byte();
        byte secondary = reader.Byte();
        byte team = reader.Byte();
        uint firstSequence = reader.UInt();
        int count = reader.Byte();
        for (int i = 0; i < count; i++)
        {
            PlayerInput input = MessageFormat.ReadInput(ref reader, firstSequence + (uint)i);
            if (reader.Failed)
            {
                return;
            }

            // Packets repeat recent inputs to survive loss, so most of them are already known.
            if (input.IsFinite && input.Sequence > session.LastQueuedInput)
            {
                session.LastQueuedInput = input.Sequence;
                session.Inputs.Enqueue(input.Normalized());
            }
        }

        if (!reader.Failed)
        {
            session.LastHeard = Stopwatch.GetTimestamp();
            session.LastClientTime = clientTime;
            session.Ping = ping;
            session.WantedPrimary = primary;
            session.WantedSecondary = secondary;
            session.WantedTeam = team;
        }
    }

    private void Simulate(Session session)
    {
        // Clients may catch up after a hiccup, but over time never get more than one input per tick.
        // That makes speed hacks by sending extra inputs pointless.
        int maxBurst = Settings.TickRate / 4;
        session.InputBudget = Math.Min(session.InputBudget + 1, maxBurst);
        while (session.Inputs.Count > maxBurst)
        {
            session.LastProcessedInput = session.Inputs.Dequeue().Sequence;
        }

        while (session.InputBudget > 0 && session.Inputs.TryDequeue(out PlayerInput input))
        {
            session.InputBudget--;
            session.LastProcessedInput = input.Sequence;
            if (!session.Alive)
            {
                continue;
            }

            if (m_Phase == MatchPhase.Result)
            {
                input = input with { Buttons = InputButtons.None };
            }

            float speedFactor = WeaponHandling.SpeedFactor(session.State, m_Weapons);
            PlayerMovement.Step(ref session.State, input, m_Map, Settings.Movement, m_TickSeconds, speedFactor);
            if (WeaponHandling.Step(ref session.State, input, m_Weapons, Settings.Movement, Settings.TickRate) is Shot shot)
            {
                Fire(session, shot, input.ViewTick);
            }
        }

        ApplyWishes(session);

        if (session.Alive && session.State.Position.Y < KillHeight)
        {
            Kill(session);
        }

        if (!session.Alive && Tick >= session.RespawnTick)
        {
            Spawn(session);
        }
    }

    /// <summary>Carries out team changes, and weapon changes shortly after a start. Later ones wait for the next life.</summary>
    private void ApplyWishes(Session session)
    {
        if (Settings.HasTeams && session.WantedTeam is 1 or 2 && session.WantedTeam != session.Team
            && TeamSize(session.WantedTeam) < TeamSize(session.Team))
        {
            session.Team = session.WantedTeam;
            m_RosterChanged = true;
            Spawn(session);
        }

        bool wantsOther = session.State.Primary.Weapon != m_Weapons.Fitting(session.WantedPrimary, 1)
            || session.State.Secondary.Weapon != m_Weapons.Fitting(session.WantedSecondary, 2);
        if (wantsOther && session.Alive && !session.HasFired && Tick - session.SpawnTick < LoadoutChangeSeconds * Settings.TickRate)
        {
            WeaponHandling.Equip(ref session.State, m_Weapons, session.WantedPrimary, session.WantedSecondary);
        }
    }

    private void Fire(Session shooter, in Shot shot, double viewTick)
    {
        shooter.HasFired = true;
        AddEvent(new GameEvent(m_NextEventId++, shooter.PlayerId, shot));
        Weapon weapon = m_Weapons[shot.Weapon];
        List<PlayerPose> targets = TargetsAt(viewTick, shooter.PlayerId);
        // Several pellets on the same player count as one hit.
        var hits = new Dictionary<ushort, (float Damage, HitZone Zone)>();
        foreach (System.Numerics.Vector3 direction in shot.Directions(weapon.Pellets))
        {
            TraceResult result = HitTest.Trace(m_Map, shot.Origin, direction, weapon, targets);
            if (result.PlayerId != 0)
            {
                (float damage, HitZone zone) = hits.GetValueOrDefault(result.PlayerId);
                hits[result.PlayerId] = (damage + result.Damage, (HitZone)Math.Max((byte)zone, (byte)result.Zone));
            }
        }

        foreach ((ushort victimId, (float damage, HitZone zone)) in hits)
        {
            Session victim = m_Sessions.Values.First(session => session.PlayerId == victimId);
            bool sameTeam = Settings.HasTeams && victim.Team == shooter.Team;
            if ((sameTeam && !Settings.FriendlyFire) || IsProtected(victim))
            {
                continue;
            }

            int points = Math.Clamp((int)MathF.Round(damage), 1, ushort.MaxValue);
            victim.Health -= points;
            bool killed = victim.Health <= 0;
            AddEvent(new GameEvent(m_NextEventId++, shooter.PlayerId, new Shot { Weapon = shot.Weapon }, victimId, (ushort)points, zone, killed));
            if (killed)
            {
                Kill(victim);
                if (!sameTeam)
                {
                    shooter.Kills = Increment(shooter.Kills);
                    m_TeamKills[shooter.Team]++;
                }
            }
        }
    }

    private void UpdateMatch()
    {
        double seconds = (Tick - m_PhaseStart) * m_TickSeconds;
        if (m_Phase == MatchPhase.Result)
        {
            if (seconds >= Settings.ResultSeconds)
            {
                StartMatch();
            }

            return;
        }

        int best = Settings.HasTeams
            ? Math.Max(m_TeamKills[1], m_TeamKills[2])
            : m_Sessions.Values.Select(session => (int)session.Kills).DefaultIfEmpty().Max();
        bool limitReached = Settings.KillLimit > 0 && best >= Settings.KillLimit;
        bool timeUp = Settings.TimeLimitSeconds > 0 && seconds >= Settings.TimeLimitSeconds;
        if (limitReached || timeUp)
        {
            m_Phase = MatchPhase.Result;
            m_PhaseStart = Tick;
            m_Winner = FindWinner(best);
        }
    }

    private ushort FindWinner(int best)
    {
        if (Settings.HasTeams)
        {
            return m_TeamKills[1] == m_TeamKills[2] ? (ushort)0 : m_TeamKills[1] > m_TeamKills[2] ? (ushort)1 : (ushort)2;
        }

        List<Session> leaders = m_Sessions.Values.Where(session => session.Kills == best).ToList();
        return leaders.Count == 1 ? leaders[0].PlayerId : (ushort)0;
    }

    private void StartMatch()
    {
        m_Phase = MatchPhase.Running;
        m_PhaseStart = Tick;
        m_Winner = 0;
        Array.Clear(m_TeamKills);
        m_RosterChanged = true;
        foreach (Session session in m_Sessions.Values)
        {
            session.Kills = 0;
            session.Deaths = 0;
            session.Alive = false;
        }

        foreach (Session session in m_Sessions.Values)
        {
            Spawn(session);
        }
    }

    private MatchState DescribeMatch()
    {
        float limit = m_Phase == MatchPhase.Result ? Settings.ResultSeconds : Settings.TimeLimitSeconds;
        float left = limit <= 0 ? 0 : limit - ((Tick - m_PhaseStart) * m_TickSeconds);
        return new MatchState(
            m_Phase, (ushort)Math.Clamp(MathF.Ceiling(left), 0, ushort.MaxValue), m_Winner,
            (ushort)Math.Min(m_TeamKills[1], ushort.MaxValue), (ushort)Math.Min(m_TeamKills[2], ushort.MaxValue));
    }

    private int TeamSize(byte team) => m_Sessions.Values.Count(session => session.Team == team);

    private byte SmallerTeam() => TeamSize(1) <= TeamSize(2) ? (byte)1 : (byte)2;

    private bool IsProtected(Session session) =>
        !session.HasFired && Tick - session.SpawnTick < Settings.SpawnProtectionSeconds * Settings.TickRate;

    private void AddEvent(in GameEvent item) => m_Events.Add((item, EventRepeats));

    /// <summary>
    /// Lag compensation: puts the other players back to where the shooter saw them.
    /// The rewind is limited, so a client cannot shoot into the distant past.
    /// </summary>
    private List<PlayerPose> TargetsAt(double viewTick, ushort shooterId)
    {
        double oldest = Tick - (Settings.MaxRewindSeconds * Settings.TickRate);
        double wanted = Math.Clamp(viewTick, oldest, Tick);
        HistoryFrame? before = null;
        HistoryFrame? after = null;
        foreach (HistoryFrame frame in m_History)
        {
            if (frame.Tick <= wanted)
            {
                before = frame;
            }
            else
            {
                after = frame;
                break;
            }
        }

        HistoryFrame? source = before ?? after;
        var targets = new List<PlayerPose>();
        foreach (Session session in m_Sessions.Values)
        {
            if (session.PlayerId == shooterId || !session.Alive)
            {
                continue;
            }

            var pose = new PlayerPose(session.PlayerId, session.State.Position, session.State.Crouching);
            // Lives differ after a respawn. Never hit somebody at the place of an earlier life.
            if (source is not null && source.Poses.TryGetValue(session.PlayerId, out HistoryPose past) && past.Life == session.Life)
            {
                pose = past.Pose;
                if (before is not null && after is not null
                    && after.Poses.TryGetValue(session.PlayerId, out HistoryPose next) && next.Life == session.Life)
                {
                    float blend = (float)((wanted - before.Tick) / (after.Tick - before.Tick));
                    pose = pose with { Position = System.Numerics.Vector3.Lerp(pose.Position, next.Pose.Position, blend) };
                }
            }

            targets.Add(pose);
        }

        return targets;
    }

    private void RecordHistory()
    {
        var poses = new Dictionary<ushort, HistoryPose>(m_Sessions.Count);
        foreach (Session session in m_Sessions.Values)
        {
            if (session.Alive)
            {
                poses[session.PlayerId] = new HistoryPose(
                    new PlayerPose(session.PlayerId, session.State.Position, session.State.Crouching), session.Life);
            }
        }

        m_History.Enqueue(new HistoryFrame(Tick, poses));
        while (m_History.Count > m_HistoryTicks)
        {
            m_History.Dequeue();
        }
    }

    private void Kill(Session session)
    {
        session.Alive = false;
        session.Health = 0;
        session.Deaths = Increment(session.Deaths);
        session.RespawnTick = Tick + (uint)(Settings.RespawnSeconds * Settings.TickRate);
        m_RosterChanged = true;
    }

    private void Spawn(Session session)
    {
        SpawnPoint spawn = FindSpawn(session);
        session.State = new PlayerState { Position = spawn.Position, Yaw = spawn.Yaw };
        WeaponHandling.Equip(ref session.State, m_Weapons, session.WantedPrimary, session.WantedSecondary);
        session.SpawnYaw = spawn.Yaw;
        session.Health = Settings.MaxHealth;
        session.Alive = true;
        session.HasFired = false;
        session.SpawnTick = Tick;
        session.Life++;
    }

    /// <summary>Prefers free places far away from all enemies, with some chance so that it stays unpredictable.</summary>
    private SpawnPoint FindSpawn(Session newcomer)
    {
        List<Session> others = m_Sessions.Values.Where(other => other != newcomer && other.Alive).ToList();
        List<Session> enemies = others.Where(other => !Settings.HasTeams || other.Team != newcomer.Team).ToList();
        SpawnPoint[] best = m_Map.Spawns
            .Where(spawn =>
            {
                Aabb bounds = PlayerState.BoundsAt(spawn.Position, PlayerState.StandingHeight);
                return others.All(other => !other.State.Bounds.Overlaps(bounds));
            })
            .Select(spawn => (Spawn: spawn, Distance: enemies
                .Select(enemy => System.Numerics.Vector3.DistanceSquared(enemy.State.Position, spawn.Position)).DefaultIfEmpty().Min(), Order: m_Random.Next()))
            .OrderByDescending(entry => entry.Distance).ThenBy(entry => entry.Order)
            .Take(SpawnChoices).Select(entry => entry.Spawn).ToArray();
        return best.Length > 0 ? best[m_Random.Next(best.Length)] : m_Map.Spawns[m_Random.Next(m_Map.Spawns.Count)];
    }

    private void SendSnapshots()
    {
        List<PlayerSnapshot> players = m_Sessions.Values.Select(session => new PlayerSnapshot(
            session.PlayerId, session.State.Position, session.State.Yaw, session.State.Pitch, session.State.Crouching, session.Alive,
            session.Team, session.Alive && IsProtected(session), session.State.Active.Weapon)).ToList();
        MatchState match = DescribeMatch();

        foreach (Session session in m_Sessions.Values)
        {
            int player = 0;
            int next = 0;
            // Usually one packet. Each packet can be used on its own, so losing one of several does little harm.
            do
            {
                m_Writer.Begin(PacketType.Snapshot)
                    .UInt(Tick).UInt(session.LastProcessedInput).UInt(session.LastClientTime)
                    .UShort((ushort)Math.Min(Stopwatch.GetElapsedTime(session.LastHeard).TotalMilliseconds, ushort.MaxValue))
                    .Int(session.Health).Bool(session.Alive).UInt(session.Life).Float(session.SpawnYaw).Byte(session.Team).Bool(session.Alive && IsProtected(session));
                MessageFormat.Write(m_Writer, match);
                MessageFormat.Write(m_Writer, session.State);

                int countPosition = m_Writer.Length;
                m_Writer.Byte(0).Byte(0);
                byte count = 0;
                while (player < players.Count && count < byte.MaxValue && Fits(MessageFormat.PlayerSize))
                {
                    if (players[player].PlayerId != session.PlayerId)
                    {
                        MessageFormat.Write(m_Writer, players[player]);
                        count++;
                    }

                    player++;
                }

                m_Writer.PatchByte(countPosition, count);
                count = 0;
                while (player == players.Count && next < m_Events.Count && count < byte.MaxValue && Fits(MessageFormat.EventSize))
                {
                    MessageFormat.Write(m_Writer, m_Events[next].Event);
                    count++;
                    next++;
                }

                m_Writer.PatchByte(countPosition + 1, count);
                Send(m_Writer, session.EndPoint);
            }
            while (player < players.Count || next < m_Events.Count);
        }

        for (int i = 0; i < m_Events.Count; i++)
        {
            m_Events[i] = (m_Events[i].Event, m_Events[i].SendsLeft - 1);
        }

        m_Events.RemoveAll(entry => entry.SendsLeft <= 0);
    }

    private void SendRoster()
    {
        const int EntriesPerPacket = 12;
        RosterEntry[][] parts = GetRoster().Chunk(EntriesPerPacket).ToArray();
        for (int part = 0; part < parts.Length; part++)
        {
            m_Writer.Begin(PacketType.Roster).UInt(Tick).UShort((ushort)part).UShort((ushort)parts.Length).Byte((byte)parts[part].Length);
            foreach (RosterEntry entry in parts[part])
            {
                m_Writer.UShort(entry.PlayerId).Text(entry.Name).Byte(entry.Team).UShort(entry.Kills).UShort(entry.Deaths).UShort(entry.PingMilliseconds);
            }

            foreach (Session session in m_Sessions.Values)
            {
                Send(m_Writer, session.EndPoint);
            }
        }
    }

    private void SendAccepted(Session session)
    {
        m_Writer.Begin(PacketType.Accepted).ULong(session.ClientId);
        MessageFormat.Write(m_Writer, new SessionInfo(
            session.Token, session.PlayerId, Settings.ServerName, m_Map.Id, m_Map.Hash, m_Weapons.Hash, Settings.ModeId, Settings.KillLimit,
            Settings.TickRate, Settings.SnapshotEveryTicks, Settings.MaxHealth, Settings.Movement));
        Send(m_Writer, session.EndPoint);
    }

    private void Reject(IPEndPoint target, ulong clientId, RejectReason reason) =>
        Send(m_Writer.Begin(PacketType.Rejected).ULong(clientId).Byte((byte)reason), target);

    private void Send(PacketWriter writer, IPEndPoint target)
    {
        BytesSent += writer.Length;
        m_Socket.Send(writer.Data, target);
    }

    private Session? FindSession(ref PacketReader reader, IPEndPoint sender)
    {
        ulong token = reader.ULong();
        return !reader.Failed && m_Sessions.TryGetValue(sender, out Session? session) && session.Token == token ? session : null;
    }

    private void DropSilentSessions()
    {
        foreach (Session session in m_Sessions.Values
                     .Where(session => Stopwatch.GetElapsedTime(session.LastHeard).TotalSeconds > SessionTimeoutSeconds).ToList())
        {
            Remove(session);
        }
    }

    private void Remove(Session session)
    {
        m_Sessions.Remove(session.EndPoint);
        m_RosterChanged = true;
    }

    private void RemoveOldHandshakes()
    {
        foreach (IPEndPoint old in m_Handshakes
                     .Where(pair => Stopwatch.GetElapsedTime(pair.Value.Started).TotalSeconds > HandshakeTimeoutSeconds)
                     .Select(pair => pair.Key).ToList())
        {
            m_Handshakes.Remove(old);
        }
    }

    private ushort NextPlayerId()
    {
        do
        {
            // 0 means "nobody" in shot events.
            m_LastPlayerId = m_LastPlayerId == ushort.MaxValue ? (ushort)1 : (ushort)(m_LastPlayerId + 1);
        }
        while (m_Sessions.Values.Any(session => session.PlayerId == m_LastPlayerId));

        return m_LastPlayerId;
    }

    private string UniqueName(string name)
    {
        string candidate = name;
        for (int i = 2; m_Sessions.Values.Any(session => session.Name == candidate); i++)
        {
            candidate = $"{name} ({i})";
        }

        return candidate;
    }

    private bool Fits(int size) => m_Writer.Length + size <= Protocol.MaxPacketSize;

    private static ushort Increment(ushort value) => value == ushort.MaxValue ? value : (ushort)(value + 1);

    private sealed record Handshake(ulong ClientId, byte[] Nonce, long Started);

    private readonly record struct HistoryPose(PlayerPose Pose, uint Life);

    private sealed record HistoryFrame(uint Tick, Dictionary<ushort, HistoryPose> Poses);

    private sealed class Session(IPEndPoint endPoint, ulong clientId, ulong token, ushort playerId, string name)
    {
        public readonly IPEndPoint EndPoint = endPoint;
        public readonly ulong ClientId = clientId;
        public readonly ulong Token = token;
        public readonly ushort PlayerId = playerId;
        public readonly string Name = name;
        public readonly Queue<PlayerInput> Inputs = new();
        public PlayerState State;
        public int Health;
        public bool Alive;
        public uint Life;
        public float SpawnYaw;
        public uint RespawnTick;
        public uint SpawnTick;
        public bool HasFired;
        public byte Team;
        public byte WantedPrimary = byte.MaxValue;
        public byte WantedSecondary = byte.MaxValue;
        public byte WantedTeam;
        public ushort Kills;
        public ushort Deaths;
        public ushort Ping;
        public uint LastQueuedInput;
        public uint LastProcessedInput;
        public uint LastClientTime;
        public int InputBudget;
        public long LastHeard = Stopwatch.GetTimestamp();
    }
}
