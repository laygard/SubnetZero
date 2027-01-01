using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>
/// The authoritative match. Has no knowledge of graphics, sound or input devices, so the same code
/// runs inside the game when a player hosts and in the dedicated server.
/// Not thread safe: all calls must come from the same thread (see <see cref="ServerHost"/>).
/// </summary>
public sealed partial class GameServer : IDisposable
{
    /// <summary>Other graphics in the middle of a match can stop the picture for 14 s the first time, because the card has to translate everything.</summary>
    private const double SessionTimeoutSeconds = 25;

    /// <summary>Whoever plays on the computer of the server has no connection that could break off. A slow picture must not end the match.</summary>
    private const double SameComputerTimeoutSeconds = 180;
    private const double HandshakeTimeoutSeconds = 10;
    private const int MaxPendingHandshakes = 256;
    private const int MaxPacketsPerTick = 20000;
    private const int EventRepeats = 3;
    private const double LoadoutChangeSeconds = 8;
    private const int SpawnChoices = 3;

    /// <summary>Starting points around the place of a team, at least.</summary>
    private const int HomeSpawns = 8;
    private const int MaxWorn = 8;
    private const float KillHeight = -20f;

    private readonly IDatagramSocket m_Socket;
    private readonly LanGuard m_Guard;
    private GameMap m_Map;
    private readonly PacketWriter m_Writer = new();
    private readonly byte[] m_Buffer = new byte[Protocol.MaxPacketSize];
    private readonly Dictionary<IPEndPoint, Handshake> m_Handshakes = [];
    private readonly Dictionary<IPEndPoint, Session> m_Sessions = [];
    private readonly Queue<HistoryFrame> m_History = new();
    private readonly List<(GameEvent Event, int SendsLeft)> m_Events = [];
    private readonly WeaponCatalog m_Weapons;
    private GameModeInfo m_Mode;
    private readonly ScriptHost m_Scripts;
    private readonly Random m_Random = new();
    private readonly int[] m_TeamKills = new int[3];
    private readonly IReadOnlyList<(ulong, int)> m_AdvertisedMods;
    private readonly ulong m_InstanceId = Protocol.RandomId();
    private readonly float m_TickSeconds;
    private readonly int m_HistoryTicks;
    private uint m_NextEventId = 1;
    private ushort m_LastPlayerId;
    private MatchPhase m_Phase;
    private ushort m_Winner;
    private bool m_Started;
    private bool m_RosterChanged;

    public GameServer(GameSettings settings, ModContent content, IDatagramSocket socket, LanGuard? guard = null, Action<string>? log = null,
        System.Collections.Concurrent.ConcurrentDictionary<ulong, bool>? tokens = null, IEnumerable<(string Id, IServerMod Mod)>? code = null)
    {
        Tokens = tokens ?? new();
        Content = content;
        m_Mode = content.Modes.GetValueOrDefault(settings.ModeId) ?? throw new ModException($"The game mode '{settings.ModeId}' does not exist.");
        settings = m_Mode.Complete(settings);
        Settings = CommonRules.Apply(settings, settings.Rules).Sanitized();
        m_Socket = socket;
        m_Guard = guard ?? new LanGuard();
        m_Log = log ?? (_ => { });
        m_Map = content.Maps.GetValueOrDefault(Settings.MapId) ?? throw new ModException($"The map '{Settings.MapId}' does not exist.");
        m_Weapons = content.Weapons;
        m_AdvertisedMods = content.TransferableFiles().GroupBy(entry => entry.Mod, entry => entry.File)
            .Select(mod => (TransferMod.ShortHash(mod.Key, mod), (int)(mod.Sum(file => file.Size) >> 10))).ToList();
        m_TickSeconds = 1f / Settings.TickRate;
        m_HistoryTicks = (int)MathF.Ceiling(Settings.MaxRewindSeconds * Settings.TickRate) + 2;
        m_ScriptSettings = [];
        ApplyRules();
        ThrowSky();
        PrepareGrid();
        m_Decor = new DecorField(m_Map, content.Decor);
        m_Breaches = new BreachField(m_Map);
        m_Things = new ThingField(m_Map);
        m_Panes = new PaneField(m_Map);
        m_Scripts = new ScriptHost(this, [content.ReadModeScript(m_Mode), .. content.Scripts]);
        foreach ((string id, IServerMod mod) in code ?? [])
        {
            m_Scripts.Add(id, mod);
        }
    }

    public GameSettings Settings { get; private set; }
    public ModContent Content { get; }

    /// <summary>Tokens of all current players. Safe to read from other threads.</summary>
    internal System.Collections.Concurrent.ConcurrentDictionary<ulong, bool> Tokens { get; }

    public uint Tick { get; private set; }
    public int Port => m_Socket.LocalPort;
    public long BytesSent { get; private set; }

    /// <summary>Packets dropped because their sender is not on the LAN.</summary>
    public long RejectedForeignPackets { get; private set; }

    public ServerAdvertisement Describe() => new(
        m_InstanceId, Protocol.Version, Protocol.GameVersion, Port, Settings.ServerName,
        Settings.ModeId, m_Map.Id, PlayerCount, Settings.MaxPlayers, Settings.Password.Length > 0)
    {
        Mods = m_AdvertisedMods,
        Match = OwnMatchInfo,
    };

    public void Step()
    {
        Tick++;
        if (!m_Started && !IsWaitingForPlayers())
        {
            Start();
        }

        ReceiveAll();
        if (!m_Started)
        {
            // Everybody who is there already only has to be kept until it begins.
            SkipInputs();
            if (Tick % (uint)Settings.TickRate == 0)
            {
                // Also shows the others that the server is still there.
                SendRoster();
            }

            DropSilentSessions();
            SendReliable();
            return;
        }

        UpdatePhase();
        ChangeGravity();
        UpdateEffects();
        UpdateWater();
        KeepAlarm();
        ShowButtonHints();
        m_Decor.Float(WaterLevel, Tick * (double)m_TickSeconds, m_Mode.StillDecor);
        m_Decor.Move(DecorSeconds, m_Map);
        ThinkBots();
        WatchTeams();
        foreach (Session session in m_Sessions.Values)
        {
            Simulate(session);
        }

        RunThroughPanes();

        m_Scripts.Tick();
        TellMoved();
        MoveEntities();
        UpdateGrenades();
        UpdateProjectiles();
        UpdateFires();
        UpdateDecor();
        UpdateThings();
        UpdateWays();
        PickUpDrops();
        UpdateZones();

        RemoveKicked();
        UpdateFigures();
        RecordHistory();
        RecordReplay();
        SendKillClips();
        DropSilentSessions();
        if (Tick % (uint)Settings.SnapshotEveryTicks == 0)
        {
            SendSnapshots();
            SendEntities();
        }

        SendReliable();

        if (m_RosterChanged || Tick % (uint)Settings.TickRate == 0)
        {
            SendRoster();
            m_RosterChanged = false;
        }
    }

    /// <summary>Whether nobody may learn right now who has killed whom.</summary>
    private bool KillsAreSecret => m_Mode.Secret && m_Phase == MatchPhase.Running;

    public IReadOnlyList<RosterEntry> GetRoster() => m_Sessions.Values
        .Select(session => new RosterEntry(
            session.PlayerId, session.Name, session.Team, KillsAreSecret ? (ushort)0 : session.Kills, KillsAreSecret ? (ushort)0 : session.Deaths, session.Ping, session.IsBot))
        .ToList();

    public void Dispose()
    {
        Evening.CloseMatch();
        m_Writer.Begin(PacketType.ServerClosing).Bool(ReloadRequested);
        // Repeated, because there is nobody left to resend it later.
        for (int i = 0; i < 3; i++)
        {
            foreach (Session session in m_Sessions.Values)
            {
                Send(m_Writer, session.EndPoint);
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
                case PacketType.Reliable:
                    if (FindSession(ref reader, sender) is Session active)
                    {
                        OnReliable(active, ref reader);
                    }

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
        ulong playerKey = reader.ULong();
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

        // The player starts as soon as the client reports that all mods are loaded.
        var session = new Session(this, sender, clientId, Protocol.RandomId(), NextPlayerId(), UniqueName(name));
        session.Team = TeamForNewcomer();
        Remember(session, playerKey);
        m_Sessions[sender] = session;
        Tokens[session.Token] = true;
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
        byte melee = reader.Byte();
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
            session.WantedMelee = melee;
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
            float falling = session.State.Velocity.Y;
            NotifyActions(session, input.Actions);
            NotifyUse(session, input.Buttons.HasFlag(InputButtons.Use));
            session.ThrowsShort = input.Buttons.HasFlag(InputButtons.Zoom);
            if (!session.Alive)
            {
                continue;
            }

            if (m_Phase == MatchPhase.Result)
            {
                input = input with { Buttons = InputButtons.None };
            }

            float speedFactor = WeaponHandling.SpeedFactor(session.State, m_Weapons);
            System.Numerics.Vector3 before = session.State.Position;
            PlayerMovement.Step(ref session.State, input, m_Map, Movement, m_TickSeconds, speedFactor);
            NoteStep(session, before);
            if (session.State.OnGround && falling < -SafeFallSpeed && Settings.FallDamage > 0)
            {
                Damage(session, null, (int)MathF.Ceiling((-falling - SafeFallSpeed) * DamagePerSpeed * Settings.FallDamage), byte.MaxValue, HitZone.Legs);
                if (!session.Alive)
                {
                    continue;
                }
            }

            if (WeaponHandling.Step(ref session.State, input, m_Weapons, Movement, Settings.TickRate) is Shot shot)
            {
                Fire(session, shot, input.ViewTick);
            }
        }

        ApplyWishes(session);
        Breathe(session);

        if (session.Alive && session.State.Position.Y < KillHeight)
        {
            Kill(session, null, null, HitZone.None);
        }

        if (!session.Alive && session.Ready && m_Mode.Respawn && m_Phase == MatchPhase.Running && Tick >= RespawnTickOf(session))
        {
            BalanceBeforeLife(session);
            Spawn(session);
        }
    }

    /// <summary>Carries out team changes, and weapon changes shortly after a start. Later ones wait for the next life.</summary>
    private void ApplyWishes(Session session)
    {
        if (m_Mode.ChoosesTeams && !session.MovedByHost && MayChangeTo(session.WantedTeam, session))
        {
            ChangeTeam(session, session.WantedTeam);
            if (m_Mode.Respawn)
            {
                Spawn(session);
            }
            else
            {
                // Waits for the next round like everybody who joins late.
                session.Alive = false;
                session.Health = 0;
            }
        }

        // Compared with the last choice and not with the hands, because a script may have given something else.
        bool wantsOther = m_Mode.FreeWeapons && session.Loadout is null && session.Equipped != (session.WantedPrimary, session.WantedSecondary, session.WantedMelee, session.WantedGrenades);
        if (wantsOther && session.Alive && !session.HasFired && Tick - session.SpawnTick < LoadoutChangeSeconds * Settings.TickRate)
        {
            Equip(session);
        }
    }

    private void Fire(Session shooter, in Shot shot, double viewTick)
    {
        shooter.HasFired = true;
        AddEvent(new GameEvent(m_NextEventId++, shooter.PlayerId, shot));
        Weapon weapon = m_Weapons[shot.Weapon];
        TellBots(shooter.State.Position, 8 + (weapon.Loudness * 45), shooter);
        if (m_Scripts.HasHandlers("WeaponFired"))
        {
            m_Scripts.Raise("WeaponFired", ("player", shooter), ("weapon", weapon.Id));
        }

        if (weapon.IsGrenade)
        {
            Throw(shooter, shot, weapon);
            return;
        }

        CountShot(shot.Weapon);
        NoteShot(shooter, weapon);
        if (weapon.Projectile is not null)
        {
            Launch(shooter, shot, weapon);
            return;
        }

        List<PlayerPose> targets = TargetsAt(viewTick, shooter.PlayerId);
        // Several pellets on the same player count as one hit.
        var hits = new Dictionary<ushort, (float Damage, HitZone Zone)>();
        foreach (System.Numerics.Vector3 direction in shot.Directions(weapon.Pellets))
        {
            TraceResult result = HitTest.Trace(m_Map, shot.Origin, direction, weapon, targets, WaterLevel);
            HurtDecor(shooter, shot.Weapon, shot.Origin, result.End);
            HurtBreaches(shooter, weapon, shot.Origin, result.End);
            HurtTires(weapon, shot.Origin, result.End);
            HurtPanes(weapon, shot.Origin, result.End);
            AlarmEntities(shooter, shot.Origin, result.End);
            if (result.ShieldOf != 0)
            {
                HitShield(shooter, result, weapon, direction);
            }

            if (result.PlayerId != 0)
            {
                (float damage, HitZone zone) = hits.GetValueOrDefault(result.PlayerId);
                hits[result.PlayerId] = (damage + result.Damage, (HitZone)Math.Max((byte)zone, (byte)result.Zone));
            }
        }

        foreach ((ushort victimId, (float damage, HitZone zone)) in hits)
        {
            Session victim = m_Sessions.Values.First(session => session.PlayerId == victimId);
            bool sameTeam = m_Mode.HasTeams && victim.Team == shooter.Team;
            if ((sameTeam && !Settings.FriendlyFire) || IsProtected(victim))
            {
                continue;
            }

            Damage(victim, shooter, Math.Clamp((int)MathF.Round(damage), 1, ushort.MaxValue), shot.Weapon, zone, shot.Origin);
            Ignite(victim, shooter, shot.Weapon);
            if (weapon.Shield is ShieldInfo own)
            {
                Push(victim, shot.Directions(1).First(), own.Push);
            }
        }
    }

    /// <param name="source">Place the damage comes from, or null if there is none, for example after a fall.</param>
    private void Damage(Session victim, Session? attacker, int points, byte weapon, HitZone zone, System.Numerics.Vector3? source = null)
    {
        if (!victim.Alive || m_Phase == MatchPhase.Result || ShowsLastKill)
        {
            return;
        }

        string? weaponId = weapon < m_Weapons.All.Count ? m_Weapons[weapon].Id : null;
        if (Settings.HeadshotOnly && zone is not (HitZone.Head or HitZone.None) && weaponId is not null && m_Weapons[weapon] is { Class: not WeaponClass.Melee, Projectile: null, Grenade: null })
        {
            return;
        }

        if (m_Scripts.HasHandlers("PlayerDamage"))
        {
            double? changed = m_Scripts.RaiseChangeable(
                "PlayerDamage",
                [("victim", victim), ("attacker", attacker), ("damage", points), ("weapon", weaponId), ("headshot", zone == HitZone.Head)],
                "damage");
            // The script may have ended the victim's life itself.
            if (changed is null or < 0.5 || !victim.Alive)
            {
                return;
            }

            points = (int)Math.Clamp(Math.Round(changed.Value), 1, ushort.MaxValue);
        }

        points = WithEffects(points, victim, attacker);
        if (points <= 0)
        {
            return;
        }

        bool armored = false;
        if (weaponId is not null)
        {
            (points, int loss) = Protection.Absorb(points, zone, m_Weapons[weapon].ArmorPenetration, victim.Armor, victim.Helmet);
            victim.Armor -= loss;
            armored = loss > 0;
        }

        if (zone != HitZone.Drowned && attacker is not null && attacker != victim && !(m_Mode.HasTeams && attacker.Team == victim.Team))
        {
            (victim.LastEnemy, victim.LastEnemyTick) = (attacker, Tick);
        }

        CountHit(weapon, victim, attacker, Math.Min(points, victim.Health), zone);
        NoteHit(weapon, victim, attacker);
        victim.Health -= points;
        bool killed = victim.Health <= 0;
        AddEvent(new GameEvent(m_NextEventId++, attacker?.PlayerId ?? 0, new Shot { Weapon = weapon }, victim.PlayerId, (ushort)points, zone, killed,
            armored, HitDirection.Bearing(victim.State.Position, source)));
        if (killed)
        {
            Kill(victim, attacker, weaponId, zone);
        }
    }

    private MatchState DescribeMatch()
    {
        double left = m_PhaseEndTick == 0 ? 0 : Math.Max(0, m_PhaseEndTick - (double)Tick) * m_TickSeconds;
        return new MatchState(
            m_Phase, (ushort)Math.Clamp(Math.Ceiling(left), 0, ushort.MaxValue), m_Winner,
            (ushort)Math.Clamp(m_TeamKills[1], 0, ushort.MaxValue), (ushort)Math.Clamp(m_TeamKills[2], 0, ushort.MaxValue), m_Goal);
    }

    private bool IsProtected(Session session) =>
        !session.HasFired && Tick - session.SpawnTick < Settings.SpawnProtectionSeconds * Settings.TickRate;

    private void AddEvent(in GameEvent item)
    {
        m_Events.Add((item, EventRepeats));
        m_ReplayEvents.Enqueue((Tick, item));
    }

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

            var pose = PoseOf(session);
            // Lives differ after a respawn. Never hit somebody at the place of an earlier life.
            if (source is not null && source.Poses.TryGetValue(session.PlayerId, out HistoryPose past) && past.Life == session.Life)
            {
                pose = past.Pose;
                if (before is not null && after is not null
                    && after.Poses.TryGetValue(session.PlayerId, out HistoryPose next) && next.Life == session.Life)
                {
                    float blend = (float)((wanted - before.Tick) / (after.Tick - before.Tick));
                    ShieldPose turned = next.Pose.Shield;
                    pose = pose with
                    {
                        Position = System.Numerics.Vector3.Lerp(pose.Position, next.Pose.Position, blend),
                        Shield = pose.Shield.Info is null || turned.Info is null ? pose.Shield : pose.Shield with
                        {
                            Yaw = pose.Shield.Yaw + (MathF.IEEERemainder(turned.Yaw - pose.Shield.Yaw, MathF.Tau) * blend),
                            Pitch = pose.Shield.Pitch + ((turned.Pitch - pose.Shield.Pitch) * blend),
                            Raised = pose.Shield.Raised + ((turned.Raised - pose.Shield.Raised) * blend),
                        },
                    };
                }
            }

            targets.Add(pose);
        }

        return targets;
    }

    private PlayerPose PoseOf(Session session) =>
        new(session.PlayerId, session.State.Position, session.State.Crouching, session.Costume?.Size ?? default, session.State.Effects.Size, session.Costume is null ? ShieldHandling.PoseOf(session.State, m_Weapons) : default);

    private void RecordHistory()
    {
        var poses = new Dictionary<ushort, HistoryPose>(m_Sessions.Count);
        foreach (Session session in m_Sessions.Values)
        {
            if (session.Alive)
            {
                poses[session.PlayerId] = new HistoryPose(
                    PoseOf(session), session.Life);
            }
        }

        m_History.Enqueue(new HistoryFrame(Tick, poses));
        while (m_History.Count > m_HistoryTicks)
        {
            m_History.Dequeue();
        }
    }

    private void Kill(Session session, Session? killer, string? weaponId, HitZone zone)
    {
        PrepareKillCam(session, killer, weaponId, zone);
        session.Alive = false;
        session.Health = 0;
        session.Deaths = Increment(session.Deaths);
        session.RespawnTick = Tick + (uint)(Settings.RespawnSeconds * Settings.TickRate);
        m_RosterChanged = true;
        SetDisguise(session, null, default);
        Undress(session);
        EndEffects(session);
        bool enemy = killer is not null && killer != session && !(m_Mode.HasTeams && killer.Team == session.Team);
        if (enemy)
        {
            killer!.Kills = Increment(killer.Kills);
        }

        NoteDeath(session, killer, weaponId, zone, enemy);

        if (m_Mode.Drops)
        {
            DropOnDeath(session);
        }

        m_Scripts.Raise("PlayerDeath", ("victim", session), ("killer", killer), ("weapon", weaponId), ("headshot", zone == HitZone.Head));
    }

    /// <summary>Building the world for the first time can stop a slow computer for several seconds.</summary>
    private static double TimeoutOf(Session session) =>
        Math.Max(Protocol.PatienceForTests, PatienceWith(session.EndPoint.Address, Stopwatch.GetElapsedTime(session.Joined).TotalSeconds));

    /// <summary>For how many seconds somebody may be silent.</summary>
    internal static double PatienceWith(IPAddress address, double secondsSinceJoined) =>
        IPAddress.IsLoopback(address) ? SameComputerTimeoutSeconds : secondsSinceJoined < Protocol.StartSeconds ? Protocol.StartSeconds : SessionTimeoutSeconds;

    private void Equip(Session session)
    {
        session.Equipped = (session.WantedPrimary, session.WantedSecondary, session.WantedMelee, session.WantedGrenades);
        session.Armor = 0;
        session.Helmet = false;
        session.Items.Clear();
        if (session.Loadout is IReadOnlyList<string> only)
        {
            WeaponHandling.Clear(ref session.State, m_Weapons);
            foreach (string id in only)
            {
                session.Give(id);
            }

            return;
        }

        if (m_Mode.FreeWeapons)
        {
            WeaponHandling.Equip(ref session.State, m_Weapons, Allowed(session.WantedPrimary, 1), Allowed(session.WantedSecondary, 2), Allowed(session.WantedMelee, 3));
            FillGrenades(session);
            RemoveBanned(session);
            return;
        }

        WeaponHandling.Clear(ref session.State, m_Weapons);
        foreach (Weapon weapon in StartWeaponsOf(session))
        {
            WeaponHandling.Give(ref session.State, m_Weapons, m_Weapons.NumberOf(weapon.Id));
        }

        RemoveBanned(session);
    }

    /// <summary>What is missing from the set of a life, or everything at its start.</summary>
    private void FillGrenades(Session session)
    {
        if (session.Loadout is not null)
        {
            return;
        }

        foreach (IGrouping<byte, byte> kind in GrenadeSet.Choose(session.WantedGrenades, StartGrenades, m_Weapons, m_Banned).GroupBy(number => number))
        {
            int carried = Enumerable.Range(WeaponHandling.FirstGrenadeSlot, WeaponHandling.LastSlot - WeaponHandling.FirstGrenadeSlot + 1)
                .Select(slot => session.State.SlotAt(slot)).Where(content => content.Weapon == kind.Key).Sum(content => content.Magazine);
            for (int i = carried; i < kind.Count(); i++)
            {
                WeaponHandling.Give(ref session.State, m_Weapons, kind.Key);
            }
        }
    }

    private void Spawn(Session session)
    {
        Place(session);
        Equip(session);
        m_Scripts.Raise("PlayerSpawn", ("player", session));
    }

    /// <summary>A new start at another place. Weapons and everything else stay.</summary>
    private void Place(Session session)
    {
        SpawnPoint spawn = FindSpawn(session);
        PlayerState old = session.State;
        old.Position = spawn.Position;
        old.Yaw = spawn.Yaw;
        old.Pitch = 0;
        old.Velocity = System.Numerics.Vector3.Zero;
        old.Modifiers = MovementModifiers.None;
        old.Frozen = false;
        old.Crouching = false;
        old.ReloadTicks = 0;
        old.CooldownTicks = 0;
        old.AimShare = 0;
        Recoil.Clear(ref old);
        old.BurstLeft = 0;
        old.SpinTicks = 0;
        old.AirJumpsUsed = 0;
        old.EyeLift = 0;
        session.State = old;
        session.SpawnYaw = spawn.Yaw;
        session.Health = Settings.MaxHealth;
        session.Alive = true;
        session.HasFired = false;
        session.SpawnTick = Tick;
        session.Life++;
        session.BurnEndTick = 0;
        session.Air = Settings.AirSeconds;
        session.LastEnemy = null;
        SetDisguise(session, null, default);
        Undress(session);
        EndEffects(session);
    }

    /// <summary>Prefers free places far away from all enemies, with some chance so that it stays unpredictable.</summary>
    private SpawnPoint FindSpawn(Session newcomer)
    {
        List<Session> others = m_Sessions.Values.Where(other => other != newcomer && other.Alive).ToList();
        List<Session> enemies = others.Where(other => !m_Mode.HasTeams || other.Team != newcomer.Team).ToList();
        List<SpawnPoint> allowed = m_Map.Spawns.Where(spawn => spawn.Group == newcomer.SpawnGroup).ToList();
        IReadOnlyList<SpawnPoint> spawns = Dry(allowed.Count > 0 ? allowed : m_Map.Spawns);
        bool atHome = newcomer.SpawnNear is not null && (allowed.Count == 0 || newcomer.SpawnGroup.Length == 0);
        if (atHome)
        {
            // Enough of them that a whole team can start at once.
            spawns = [.. spawns.OrderBy(spawn => System.Numerics.Vector3.DistanceSquared(spawn.Position, newcomer.SpawnNear!.Value))
                .Take(Math.Max(Math.Max(HomeSpawns, spawns.Count / 4), TeamSize(newcomer.Team)))];
        }

        // Teams that start together do not need to keep a distance from each other.
        int choices = atHome || (allowed.Count > 0 && newcomer.SpawnGroup.Length > 0) ? int.MaxValue : SpawnChoices;
        SpawnPoint[] best = spawns
            .Where(spawn =>
            {
                Aabb bounds = PlayerState.BoundsAt(spawn.Position, PlayerState.StandingHeight);
                return others.All(other => !other.State.Bounds.Overlaps(bounds));
            })
            .Select(spawn => (Spawn: spawn, Distance: enemies
                .Select(enemy => System.Numerics.Vector3.DistanceSquared(enemy.State.Position, spawn.Position)).DefaultIfEmpty().Min(), Order: m_Random.Next()))
            .OrderByDescending(entry => entry.Distance).ThenBy(entry => entry.Order)
            .Take(choices).Select(entry => entry.Spawn).ToArray();
        return best.Length > 0 ? best[m_Random.Next(best.Length)] : spawns[m_Random.Next(spawns.Count)];
    }

    private void SendSnapshots()
    {
        List<PlayerSnapshot> players = m_Sessions.Values.Select(session => new PlayerSnapshot(
            session.PlayerId, session.State.Position, session.State.Yaw, session.State.Pitch, session.State.Crouching, session.Alive,
            session.Team, session.Alive && IsProtected(session), session.State.Active.Weapon, session.Alive && session.State.ReloadTicks > 0) { Shield = ShieldLook.Of(session.State, m_Weapons) }).ToList();
        MatchState match = DescribeMatch();

        foreach (Session session in m_Sessions.Values.Where(session => !session.IsBot))
        {
            int player = 0;
            int next = 0;
            IReadOnlyList<GameEvent> events = EventsFor(session);
            // Usually one packet. Each packet can be used on its own, so losing one of several does little harm.
            do
            {
                m_Writer.Begin(PacketType.Snapshot)
                    .UInt(Tick).UInt(session.LastProcessedInput).UInt(session.LastClientTime)
                    .UShort((ushort)Math.Min(Stopwatch.GetElapsedTime(session.LastHeard).TotalMilliseconds, ushort.MaxValue))
                    .Bool(session.Alive).UInt(session.Life).Float(session.SpawnYaw).Byte(session.Team).Bool(session.Alive && IsProtected(session));
                MessageFormat.Write(m_Writer, match);
                MessageFormat.Write(m_Writer, new OwnStatus(
                    session.Health, (ushort)session.Armor, session.Helmet, session.Money, session.ShopOpen, SideOf(session), SecondsUntilRespawn(session), session.Air / Settings.AirSeconds));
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
                while (player == players.Count && next < events.Count && count < byte.MaxValue && Fits(MessageFormat.EventSize))
                {
                    MessageFormat.Write(m_Writer, events[next]);
                    count++;
                    next++;
                }

                m_Writer.PatchByte(countPosition + 1, count);
                Send(m_Writer, session.EndPoint);
            }
            while (player < players.Count || next < events.Count);
        }

        for (int i = 0; i < m_Events.Count; i++)
        {
            m_Events[i] = (m_Events[i].Event, m_Events[i].SendsLeft - 1);
        }

        m_Events.RemoveAll(entry => entry.SendsLeft <= 0);
    }

    /// <summary>What one player may know. A secret that is sent and only not shown would be none.</summary>
    private IReadOnlyList<GameEvent> EventsFor(Session session) => !KillsAreSecret
        ? m_Events.ConvertAll(entry => entry.Event.VictimId == session.PlayerId ? entry.Event : entry.Event with { From = null })
        : m_Events.Select(entry => entry.Event).Where(item => !item.IsHit || item.ShooterId == session.PlayerId || item.VictimId == session.PlayerId)
            // The direction stays: whoever is hit feels it and could have seen the shot as well.
            .Select(item => item.IsHit && item.ShooterId != session.PlayerId ? item with { ShooterId = 0, Shot = new Shot { Weapon = byte.MaxValue } }
                : item.VictimId == session.PlayerId ? item : item with { From = null }).ToList();

    private float SecondsUntilRespawn(Session session) =>
        session.Alive || !m_Mode.Respawn || m_Phase != MatchPhase.Running || RespawnTickOf(session) <= Tick ? 0 : (RespawnTickOf(session) - Tick) * m_TickSeconds;

    private void SetDisguise(Session session, string? model, System.Numerics.Vector3 size, float scale = 1)
    {
        if (model is null && session.Costume is null)
        {
            return;
        }

        var message = new DisguiseMessage(session.PlayerId, model ?? "", size, scale);
        session.Costume = model is null ? null : message;
        session.Form = null;
        SendToAll(message);
    }

    private void Wear(Session session, WornMessage thing)
    {
        if (thing.Model.Length == 0)
        {
            if (session.Worn.Remove(thing.Part))
            {
                SendToAll(thing);
            }
        }
        else if (session.Alive && session.Worn.GetValueOrDefault(thing.Part) != thing && (session.Worn.ContainsKey(thing.Part) || session.Worn.Count < MaxWorn))
        {
            session.Worn[thing.Part] = thing;
            SendToAll(thing);
        }
    }

    private void Undress(Session session)
    {
        foreach (WornMessage thing in session.Worn.Values.ToList())
        {
            Wear(session, thing with { Model = "" });
        }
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
                m_Writer.UShort(entry.PlayerId).Text(entry.Name).Byte(entry.Team).UShort(entry.Kills).UShort(entry.Deaths).UShort(entry.PingMilliseconds).Bool(entry.IsBot);
            }

            // Whoever has not started yet wants to know which side the teams are on.
            m_Writer.Byte((byte)m_Attackers);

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
            session.Token, session.PlayerId, Settings.ServerName, m_Map.Id, Content.Hash, m_Mode.Id, (byte)m_Mode.Teams,
            Settings.TickRate, Settings.SnapshotEveryTicks, Settings.MaxHealth, Movement) { Match = OwnMatchInfo });
        Send(m_Writer, session.EndPoint);
    }

    private void Reject(IPEndPoint target, ulong clientId, RejectReason reason) =>
        Send(m_Writer.Begin(PacketType.Rejected).ULong(clientId).Byte((byte)reason), target);

    private void Send(PacketWriter writer, IPEndPoint target)
    {
        if (target.Address.Equals(IPAddress.None))
        {
            return; // a bot
        }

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
                     .Where(session => !session.IsBot).Where(session => session.Reliable.Overflowed || Stopwatch.GetElapsedTime(session.LastHeard).TotalSeconds > TimeoutOf(session)).ToList())
        {
            Remove(session);
        }
    }

    private void Remove(Session session)
    {
        Forget(session);
        Undress(session);
        EndEffects(session);
        if (session.Ready)
        {
            // Scripts can still use the player at this moment.
            m_Scripts.Raise("PlayerLeave", ("player", session));
        }

        m_Sessions.Remove(session.EndPoint);
        Tokens.TryRemove(session.Token, out _);
        m_RosterChanged = true;
        m_Scripts.ForgetPlayer(session);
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

    private sealed class Session(GameServer server, IPEndPoint endPoint, ulong clientId, ulong token, ushort playerId, string name) : IScriptPlayer
    {
        public readonly IPEndPoint EndPoint = endPoint;
        public readonly ulong ClientId = clientId;
        public readonly ulong Token = token;
        public readonly ushort PlayerId = playerId;
        public readonly string Name = name;
        public readonly Queue<PlayerInput> Inputs = new();
        public readonly ReliableStream Reliable = new();
        public readonly HashSet<string> Zones = [];
        public PlayerState State;
        public int Health;
        public bool Ready;
        public bool Alive;
        public uint Life;
        public float SpawnYaw;
        public uint RespawnTick;

        /// <summary>The replay of the last death is over then. 0 if there is none.</summary>
        public uint KillCamUntil;
        public KillCamWish KillCam;
        public uint SpawnTick;
        public bool HasFired;
        public byte Team;
        public byte WantedPrimary = byte.MaxValue;
        public byte WantedSecondary = byte.MaxValue;
        public byte WantedMelee = byte.MaxValue;

        /// <summary>Always replaced as a whole, never changed.</summary>
        public byte[] WantedGrenades = [];
        public (byte Primary, byte Secondary, byte Melee, byte[]? Grenades) Equipped;
        public byte WantedTeam;
        public bool MovedByHost;
        public ushort HeldActions;
        /// <summary>What the player has chosen.</summary>
        public Cosmetics Cosmetics = Cosmetics.Default;

        /// <summary>What everybody sees.</summary>
        public Cosmetics Shown = Cosmetics.Default;
        public DisguiseMessage? Costume;

        /// <summary>What a script has decided for this player, instead of the own choice.</summary>
        public string? Figure;
        public IReadOnlyList<string>? Loadout;

        /// <summary>The costume that belongs to an effect and ends with it.</summary>
        public DisguiseMessage? Form;
        public readonly Dictionary<string, WornMessage> Worn = [];
        public readonly Dictionary<string, TimedEffect> Effects = [];
        public float DamageFactor = 1;
        public float TakenFactor = 1;
        public float Healed;
        public uint ConfusedUntil;
        public BotGoal? WantedGoal;
        public BotGoal? DetourTo;
        public uint DetourUntil;
        public System.Numerics.Vector3? SpawnNear;
        public BotBrain? Brain;
        public int BotNumber;

        /// <summary>What a script wants instead of the setting of the host.</summary>
        public int? WantedSkill;
        public uint ThinkingLife;
        public double BlindUntil;
        public uint BurnEndTick;
        public Session? BurnOwner;
        public byte BurnWeapon;

        /// <summary>Seconds of breath that are left.</summary>
        public float Air;
        public float DrownedFor;

        /// <summary>Since when the head is under water.</summary>
        public uint DivedTick;
        public Session? LastEnemy;
        public uint LastEnemyTick;
        public BotGoal? DryGoal;
        public readonly List<Session> Seen = [];
        public ulong PlayerKey;

        /// <summary>Under which this person is counted, see <see cref="Net.Evening"/>.</summary>
        public string? EveningKey;
        public bool Returned;
        public int Armor;
        public bool Helmet;
        public int Money;
        public bool ShopOpen;
        public bool Using;
        public bool ThrowsShort;
        public string SpawnGroup = "";
        public readonly HashSet<string> Items = [];
        public ushort Kills;
        public ushort Deaths;
        public ushort Ping;
        public uint LastQueuedInput;
        public uint LastProcessedInput;
        public uint LastClientTime;
        public int InputBudget;
        public readonly long Joined = Stopwatch.GetTimestamp();
        public long LastHeard = Stopwatch.GetTimestamp();

        ushort IScriptPlayer.Id => PlayerId;

        string IScriptPlayer.Name => Name;

        bool IScriptPlayer.Alive => Alive;

        System.Numerics.Vector3 IScriptPlayer.Position
        {
            get => State.Position;
            set => State.Position = value;
        }

        System.Numerics.Vector3 IScriptPlayer.Velocity
        {
            get => State.Velocity;
            set
            {
                State.Velocity = value;
                State.OnGround = State.OnGround && value.Y <= 0;
            }
        }

        float IScriptPlayer.Yaw
        {
            get => State.Yaw;
            set => State.Yaw = SpawnYaw = value;
        }

        float IScriptPlayer.Pitch => State.Pitch;

        bool IScriptPlayer.OnGround => State.OnGround;

        bool IScriptPlayer.Crouching => State.Crouching;

        string IScriptPlayer.Weapon => server.m_Weapons[State.Active.Weapon].Id;

        byte IScriptPlayer.Team
        {
            get => Team;
            set
            {
                Team = value;
                WantedTeam = 0;
                server.m_RosterChanged = true;
            }
        }

        int IScriptPlayer.Health
        {
            get => Health;
            set => Health = Alive ? value : 0;
        }

        int IScriptPlayer.Kills
        {
            get => Kills;
            set
            {
                Kills = (ushort)Math.Clamp(value, 0, ushort.MaxValue);
                server.m_RosterChanged = true;
            }
        }

        int IScriptPlayer.Deaths
        {
            get => Deaths;
            set
            {
                Deaths = (ushort)Math.Clamp(value, 0, ushort.MaxValue);
                server.m_RosterChanged = true;
            }
        }

        MovementModifiers IScriptPlayer.Modifiers
        {
            get => State.Modifiers;
            set => State.Modifiers = value;
        }

        public void Hurt(int damage, IScriptPlayer? attacker) => server.Damage(this, attacker as Session, damage, byte.MaxValue, HitZone.None);

        public void Respawn()
        {
            if (Ready)
            {
                server.Spawn(this);
            }
        }

        public void HoldRespawn(double seconds)
        {
            if (!Alive)
            {
                RespawnTick = server.Tick + (uint)(seconds * server.Settings.TickRate);
            }
        }

        int IScriptPlayer.Armor
        {
            get => Armor;
            set => Armor = value;
        }

        bool IScriptPlayer.Helmet
        {
            get => Helmet;
            set => Helmet = value;
        }

        int IScriptPlayer.Money
        {
            get => Money;
            set => Money = Math.Max(0, value);
        }

        bool IScriptPlayer.Frozen
        {
            get => State.Frozen;
            set => State.Frozen = value;
        }

        bool IScriptPlayer.Using => Using && Alive;

        bool IScriptPlayer.ShopOpen
        {
            get => ShopOpen;
            set => ShopOpen = value;
        }

        string IScriptPlayer.SpawnGroup
        {
            get => SpawnGroup;
            set => SpawnGroup = value;
        }

        System.Numerics.Vector3? IScriptPlayer.SpawnNear
        {
            get => SpawnNear;
            set => SpawnNear = value;
        }

        ISet<string> IScriptPlayer.Items => Items;

        public bool Give(string weaponId)
        {
            int number = server.m_Weapons.All.ToList().FindIndex(weapon => weapon.Id == weaponId);
            return number >= 0 && WeaponHandling.Give(ref State, server.m_Weapons, (byte)number) is not null;
        }

        public bool IsBot => Brain is not null;

        public void GoTo(System.Numerics.Vector3? position, float radius, bool use, bool hold, bool hurry)
        {
            if (Brain is not null)
            {
                WantedGoal = position is System.Numerics.Vector3 place ? new BotGoal(server.m_Grid!.NearestPlace(place) ?? place, radius, use, hold, hurry) : null;
            }
        }

        public void SetSkill(int? level) => WantedSkill = level;

        public void Detour(System.Numerics.Vector3 position, double seconds) => server.Detour(this, position, seconds);

        public void SetEffect(string id, EffectDescription? effect) => server.SetEffect(this, TextRules.Clean(id, 60), effect);

        public double EffectSecondsLeft(string id) => Effects.TryGetValue(id, out TimedEffect? running) ? Math.Max(0, (double)running.EndTick - server.Tick) * server.m_TickSeconds : 0;

        public bool Buy(string id) => server.Buy(this, id);

        public void SetLoadout(IReadOnlyList<string>? weapons) => Loadout = weapons;

        public void SetFigure(string? character) => Figure = character;

        public void ResetInventory() => server.Equip(this);

        public void Refill()
        {
            WeaponHandling.Refill(ref State, server.m_Weapons);
            server.FillGrenades(this);
        }

        public void Relocate()
        {
            if (Ready)
            {
                server.Place(this);
            }
        }

        public void Bench()
        {
            Alive = false;
            Health = 0;
            server.Undress(this);
            server.EndEffects(this);
        }

        public bool Disguised => Costume is not null;

        public void Disguise(string? model, System.Numerics.Vector3 size)
        {
            if (Alive || model is null)
            {
                server.SetDisguise(this, model, size);
            }
        }

        public void Wear(string part, WornDescription? thing) => server.Wear(this, new WornMessage(
            PlayerId, TextRules.Clean(part, 60), thing?.Model ?? "", TextRules.Clean(thing?.Color ?? "", 9), TextRules.Clean(thing?.Bone ?? "", 40), thing?.Position ?? default));

        public void CoverScreen(string color, double seconds) => server.SendTo(this, new CoverMessage(TextRules.Clean(color, 9), (float)seconds));

        public void Message(string text) => server.SendTo(this, new ChatMessage(text));

        public void Notice(string text) => server.SendTo(this, new NoticeMessage(text));

        public void Hud(string key, string text) => server.SendTo(this, new HudMessage(key, text));

        public void ShowMenu(int number, string title, IReadOnlyList<string> items) => server.SendTo(this, new MenuMessage(number, title, items));

        public void PlaySound(string file, float volume) => server.SendTo(this, new SoundMessage(file, volume));
    }
}
