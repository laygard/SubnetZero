using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

public enum ClientStatus
{
    Connecting,

    /// <summary>Accepted by the server, but mods are still being transferred or loaded.</summary>
    Loading,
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
    BadMods,
    Kicked,
    Left,

    /// <summary>The server continues with other mods in a moment. Joining again loads what is new.</summary>
    ModsChanged,

    /// <summary>A mod with C# code is missing. Only the player can install it.</summary>
    LibraryMissing,
}

/// <summary>
/// The player's side of the connection: sends inputs, predicts the own movement,
/// corrects it when the server disagrees and smooths the movement of others.
/// </summary>
public sealed partial class GameClient : IDisposable
{
    private const double RetrySeconds = 0.25;
    private const double ConnectTimeoutSeconds = 5;
    private const double ConnectionTimeoutSeconds = 5;
    private const int InputsPerPacket = 6;
    private const int MaxPendingInputs = 256;
    private const uint EventMemory = 1000;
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
    private readonly Queue<GameEvent> m_Events = new();
    private readonly Dictionary<ushort, RosterEntry[]> m_RosterParts = [];
    private readonly Dictionary<ushort, DisguiseMessage> m_Disguises = [];
    private readonly Dictionary<ushort, float> m_Sizes = [];
    private readonly List<RunningEffect> m_Effects = [];
    private readonly Dictionary<ushort, IReadOnlyList<WornMessage>> m_Worn = [];
    private readonly ModCache m_Cache;
    private readonly TransferOptions m_Transfer;
    private readonly ReliableStream m_Reliable = new();
    private readonly PacketWriter m_MessageWriter = new();
    private readonly Queue<ServerMessage> m_Messages = new();
    private double m_Joined;
    private readonly Dictionary<ushort, RemoteEntity> m_Entities = [];
    private readonly Dictionary<string, MarkerMessage> m_Markers = [];
    private GameModeInfo? m_Mode;
    private bool m_Shop;
    private readonly Dictionary<ushort, Cosmetics> m_Cosmetics = [];
    private ModDownload? m_Download;
    private ModContent? m_Content;
    private SessionInfo? m_Session;
    private GameMap? m_Map;
    private DecorField? m_Decor;
    private PaneField? m_Panes;
    private byte[]? m_Nonce;
    private PlayerState m_State;
    private Vector3 m_PreviousPosition;
    private Vector3 m_Correction;
    private double m_LastSend = double.NegativeInfinity;
    private double m_LastHeard;
    private double m_LastPoll;
    private double m_TickOffset;
    private bool m_HasTickOffset;
    private uint m_Sequence;
    private uint m_NewestSnapshot;
    private readonly HashSet<uint> m_SeenEvents = [];
    private uint m_NewestEventId;
    private uint m_RosterTick;
    private uint m_Life;

    public GameClient(IPEndPoint server, string playerName, string password, ModCache cache, IDatagramSocket? socket = null, TransferOptions? transfer = null)
    {
        m_Cache = cache;
        m_Transfer = transfer ?? new TransferOptions();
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

    /// <summary>The windows of the map and what is left of them.</summary>
    public PaneField Panes => m_Panes ?? throw new InvalidOperationException("Not connected yet.");

    /// <summary>The loose decoration and what is left of it.</summary>
    public DecorField Decor => m_Decor ?? throw new InvalidOperationException("Not connected yet.");
    public OwnStatus Own { get; private set; }
    public int Health => Own.Health;

    /// <summary>Which side the player is on, null if both sides can buy the same.</summary>
    public bool? IsAttacker => Own.Attacker;

    /// <summary>Numbers of weapons that are not allowed on this server.</summary>
    public IReadOnlyList<byte> BannedWeapons { get; private set; } = [];

    /// <summary>How many grenades a life begins with. 0 in modes where they are bought or do not exist.</summary>
    public int StartGrenades { get; private set; }

    /// <summary>Decided by the server, so that nobody sees more than others.</summary>
    public bool IsNight { get; private set; }
    public Weather Weather { get; private set; }

    /// <summary>Seconds since the start of the server at the moment that is on the screen, for everything that all players have to see at once.</summary>
    public double WorldSeconds => ViewTick() / Session.TickRate;

    /// <summary>What the water of the map does. How high it is stands in <see cref="State"/>.</summary>
    public WaterPhase Water { get; private set; }

    /// <summary>The red alarm runs, see <see cref="MapLight.RedAlert"/>.</summary>
    public bool Alarm { get; private set; }

    /// <summary>True if the alarm never ends and only the emergency light is on.</summary>
    public bool AlarmAlways { get; private set; }

    /// <summary>Until the water does something else, 0 if it stays like this.</summary>
    public float WaterSecondsLeft => m_WaterSeconds <= 0 ? 0 : MathF.Max(0, m_WaterSeconds - (float)Stopwatch.GetElapsedTime(m_WaterTold).TotalSeconds);

    private float m_WaterSeconds;
    private long m_WaterTold;

    /// <summary>Name of the current phase, given by the mode.</summary>
    public string Phase { get; private set; } = "";

    /// <summary>Recognizes this player when coming back after a lost connection.</summary>
    public ulong PlayerKey { get; init; }

    /// <summary>
    /// Whoever draws a world needs time to build it. Then the server only hears after <see cref="EnterWorld"/> that this player is ready,
    /// so nobody stands around in the match and gets shot while still looking at a loading screen.
    /// </summary>
    public bool BuildsWorld { get; init; }

    /// <summary>Everything from the server is there and <see cref="EnterWorld"/> can follow.</summary>
    public bool CanBuildWorld => Status == ClientStatus.Loading && m_Content is not null;

    /// <summary>What the server has said about itself, null before it has answered.</summary>
    public SessionInfo? KnownSession => m_Session;

    public bool Alive { get; private set; }
    public byte Team { get; private set; }

    /// <summary>Freshly started and not to be hurt yet.</summary>
    public bool Protected { get; private set; }

    public MatchState Match { get; private set; }
    public ModContent Content => m_Content ?? throw new InvalidOperationException("Not connected yet.");
    public WeaponCatalog Weapons => Content.Weapons;
    public IReadOnlyList<ModAction> Actions { get; private set; } = [];
    public IReadOnlyCollection<RemoteEntity> Entities => m_Entities.Values;

    /// <summary>Places that the mode has marked.</summary>
    public IReadOnlyCollection<MarkerMessage> Markers => m_Markers.Values.Any(marker => marker.Player != 0) ? m_Markers.Values.Select(AtPlayer).ToList() : m_Markers.Values;

    /// <summary>The same without those that the player carries around.</summary>
    public IReadOnlyCollection<MarkerMessage> OtherMarkers => Markers.Where(marker => marker.Player != Session.PlayerId).ToList();

    /// <summary>The tree of a tournament, or null if the mode has none at the moment.</summary>
    public BracketDescription? Bracket { get; private set; }

    /// <summary>The mode of this server, with what the host has chosen.</summary>
    public GameModeInfo Mode
    {
        get
        {
            GameModeInfo mode = Content.Modes[Session.ModeId];
            if (!mode.LetsHostChooseShop)
            {
                return mode;
            }

            // Asked for several times in every picture.
            return m_Mode?.Shop == m_Shop ? m_Mode : m_Mode = mode.WithShop(m_Shop);
        }
    }

    /// <summary>Details about a refused mod, in English.</summary>
    public string ReasonDetails { get; private set; } = "";

    /// <summary>What has to be installed by hand, after <see cref="DisconnectReason.LibraryMissing"/>.</summary>
    public CSharpModMissingException? MissingLibrary { get; private set; }

    /// <summary>C# libraries that belong to this server and run on this computer, too.</summary>
    public IReadOnlyList<CSharpMod> Libraries => m_Download?.Libraries ?? [];

    /// <summary>Transfer of missing mods: mod name, received and total bytes.</summary>
    public (string Mod, long Received, long Total) Progress =>
        m_Download is null ? ("", 0, 0) : (m_Download.CurrentMod, m_Download.ReceivedBytes, m_Download.TotalBytes);

    public double? LoadingSecondsLeft => m_Download?.SecondsLeft;

    /// <summary>How much of it came from other players, and how much was passed on to them.</summary>
    public (long FromPlayers, long PassedOn) Exchange => m_Download is null ? (0, 0) : (m_Download.FromPlayersBytes, m_Download.SharedBytes);

    public Weapon ActiveWeapon => Weapons[m_State.Active.Weapon];

    /// <summary>What the next pull of the trigger does with the weapon in the hands.</summary>
    public FireMode ActiveFireMode => WeaponHandling.FireModeOf(m_State, ActiveWeapon);

    /// <summary>False if the weapon has only one fire mode, then there is nothing worth showing.</summary>
    public bool HasFireModes => ActiveWeapon.ModeCount > 1;

    /// <summary>Id of the grenade in a launcher, or null for its usual shot.</summary>
    public string? ActiveLoad => WeaponHandling.LoadOf(m_State, ActiveWeapon);

    // Wishes, sent along with every input. The server applies them when the rules allow it.
    public byte WantedPrimary { get; set; } = byte.MaxValue;
    public byte WantedSecondary { get; set; } = byte.MaxValue;
    public byte WantedMelee { get; set; } = byte.MaxValue;

    /// <summary>1 or 2, or 0 to stay.</summary>
    public byte WantedTeam { get; set; }

    /// <summary>Held keys of mod actions, one bit each in the order of <see cref="Actions"/>.</summary>
    public ushort HeldActions { get; set; }
    public double PingMilliseconds { get; private set; }

    /// <summary>Changes with every respawn. The view should then turn to <see cref="SpawnYaw"/>.</summary>
    public uint Life => m_Life;

    public float SpawnYaw { get; private set; }
    public float TickSeconds => 1f / Session.TickRate;
    public IReadOnlyList<RosterEntry> Roster { get; private set; } = [];

    /// <summary>The team that attacks at the moment, 0 before the first list of players.</summary>
    public byte AttackingTeam { get; private set; }

    /// <summary>Whether this player may begin in a team. See <see cref="EnterWorld"/>.</summary>
    public bool CanStartIn(byte team) => FirstTeam.IsOpen(Roster, Session.PlayerId, team, Session.Match?.Changed.Any(rule => rule.Id == "balance_teams" && rule.Value < 0.5) != true);

    /// <summary>Largest correction the server ever made to the predicted position, in meters. For tests and diagnostics.</summary>
    public float LargestCorrection { get; private set; }

    /// <summary>For tests that move somebody by hand first.</summary>
    internal void ResetCorrection() => LargestCorrection = 0;

    /// <summary>How far other players are shown in the past, so that there are always two snapshots to blend.</summary>
    private double InterpolationTicks => Session.SnapshotEveryTicks + 1.0;

    private double Now => Stopwatch.GetElapsedTime(m_Started).TotalSeconds;

    /// <summary>Receives packets and keeps the connection attempt going. Call every frame.</summary>
    public void Poll()
    {
        // Who was busy with loading or drawing could not hear anything. That is not the silence of the server.
        double pause = Now - m_LastPoll;
        m_LastPoll = Now;
        if (pause > 0.5)
        {
            m_LastHeard += pause - 0.5;
        }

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
        else if (Status != ClientStatus.Disconnected)
        {
            double timeout = Math.Max(Protocol.PatienceForTests, Now - m_Joined < Protocol.StartSeconds ? Protocol.StartSeconds : ConnectionTimeoutSeconds);
            if (Now - m_LastHeard > timeout)
            {
                Disconnect(DisconnectReason.ConnectionLost);
                return;
            }

            if (Status == ClientStatus.Loading)
            {
                ContinueLoading();
            }

            m_Writer.Begin(PacketType.Reliable).ULong(Session.Token);
            if (m_Reliable.Write(m_Writer))
            {
                m_Socket.Send(m_Writer.Data, m_ServerEndPoint);
            }
        }
    }

    /// <summary>
    /// Advances the own player by one tick. Call <see cref="SessionInfo.TickRate"/> times per second.
    /// Returns a predicted shot for immediate feedback; damage is decided by the server.
    /// </summary>
    public Shot? Tick(InputButtons buttons, float yaw, float pitch, byte slot = 0)
    {
        if (Status != ClientStatus.Connected)
        {
            return null;
        }

        PlayerInput input = new PlayerInput(++m_Sequence, buttons, yaw, pitch, ViewTick(), slot, HeldActions).Normalized();
        m_PendingInputs.Add(input);
        if (m_PendingInputs.Count > MaxPendingInputs)
        {
            m_PendingInputs.RemoveAt(0);
        }

        SendInputs();
        m_PreviousPosition = m_State.Position;
        return Alive ? Predict(input) : null;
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

    /// <summary>Messages from mods for the user interface.</summary>
    public bool TryGetMessage(out ServerMessage? message) => m_Messages.TryDequeue(out message);

    public Cosmetics GetCosmetics(ushort playerId) => m_Cosmetics.GetValueOrDefault(playerId) ?? Cosmetics.Default;

    public void SendCosmetics(Cosmetics cosmetics) =>
        m_Reliable.Send(ModMessageFormat.Write(m_MessageWriter.Clear().Byte((byte)ClientMessageType.Cosmetics), cosmetics));

    /// <param name="id">Weapon or item. The server decides and answers with a notice if it does not work.</param>
    public void Buy(string id) => m_Reliable.Send(m_MessageWriter.Clear().Byte((byte)ClientMessageType.Buy).Text(id));

    /// <summary>What a player looks like instead of a person, or null.</summary>
    /// <summary>1 for the usual size.</summary>
    public float GetSize(ushort playerId) => m_Sizes.GetValueOrDefault(playerId, 1);

    /// <summary>Timed effects on the own player, the first one first.</summary>
    public IReadOnlyList<RunningEffect> Effects => m_Effects;

    public DisguiseMessage? GetDisguise(ushort playerId) => m_Disguises.GetValueOrDefault(playerId);

    /// <summary>Models that a player carries on the body. A new list after each change.</summary>
    public IReadOnlyList<WornMessage> GetWorn(ushort playerId) => m_Worn.GetValueOrDefault(playerId) ?? [];

    private MarkerMessage AtPlayer(MarkerMessage marker) => marker.Player == 0 ? marker
        : marker.Player == Session.PlayerId ? marker with { Position = m_State.Position }
        : m_Remotes.TryGetValue(marker.Player, out RemotePlayer? player) ? marker with { Position = player.At(ViewTick()).Position } : marker;

    /// <summary>The most important first, see <see cref="GrenadeSet"/>. The server decides whether it still counts for this life.</summary>
    public void WishGrenades(IReadOnlyCollection<byte> numbers) =>
        m_Reliable.Send(m_MessageWriter.Clear().Byte((byte)ClientMessageType.Grenades).Byte((byte)Math.Min(numbers.Count, GrenadeSet.Most)).Bytes([.. numbers.Take(GrenadeSet.Most)]));

    /// <summary>Drops the weapon in the hands.</summary>
    public void DropWeapon() => m_Reliable.Send(m_MessageWriter.Clear().Byte((byte)ClientMessageType.Drop));

    public void SelectMenuItem(int menu, int item) =>
        m_Reliable.Send(m_MessageWriter.Clear().Byte((byte)ClientMessageType.MenuSelected).Int(menu).Byte((byte)item));

    public bool TryGetEvent(out GameEvent item) => m_Events.TryDequeue(out item);

    /// <summary>Where the pellets of a shot end on this computer's screen. Only for drawing.</summary>
    /// <param name="players">Where everybody is, if it is not what happens right now.</param>
    /// <param name="disguiseOf">Belongs to the players of another time.</param>
    public IReadOnlyList<TraceResult> TraceForDisplay(Shot shot, ushort shooterId, IReadOnlyList<PlayerSnapshot>? players = null, Func<ushort, DisguiseMessage?>? disguiseOf = null)
    {
        if (shot.Weapon >= Weapons.All.Count)
        {
            return [];
        }

        Weapon weapon = Weapons[shot.Weapon];
        List<PlayerPose> targets = (players ?? GetRemotePlayers()).Where(player => player.Alive && player.PlayerId != shooterId)
            .Select(player => new PlayerPose(player.PlayerId, player.Position, player.Crouching, (disguiseOf ?? GetDisguise)(player.PlayerId)?.Size ?? default, disguiseOf is null ? GetSize(player.PlayerId) : player.Size, player.Shield.PoseOf(Weapons, player.Yaw, player.Pitch))).ToList();
        if (players is null && Alive && shooterId != Session.PlayerId && ShieldHandling.Of(m_State, Weapons) is not null)
        {
            // So one can see what hits the own shield.
            targets.Add(new PlayerPose(Session.PlayerId, m_State.Position, m_State.Crouching, default, GetSize(Session.PlayerId), ShieldHandling.PoseOf(m_State, Weapons)));
        }

        return shot.Directions(weapon.Pellets).Select(direction => HitTest.Trace(Map, shot.Origin, direction, weapon, targets, m_State.WaterLevel)).ToList();
    }

    public void Dispose()
    {
        m_Download?.Dispose();
        if (Status is ClientStatus.Connected or ClientStatus.Loading)
        {
            for (int i = 0; i < 3; i++)
            {
                m_Socket.Send(m_Writer.Begin(PacketType.Leave).ULong(Session.Token).Data, m_ServerEndPoint);
            }

            Disconnect(DisconnectReason.Left);
        }

        m_Socket.Dispose();
    }

    private Shot? Predict(PlayerInput input)
    {
        if (Match.Phase == MatchPhase.Result)
        {
            input = input with { Buttons = InputButtons.None };
        }

        MoveThings();
        PlayerMovement.Step(ref m_State, input, Map, Session.Movement, TickSeconds, WeaponHandling.SpeedFactor(m_State, Weapons));
        return WeaponHandling.Step(ref m_State, input, Weapons, Session.Movement, Session.TickRate);
    }

    /// <summary>Moves what floats to where it is in the picture. Once for every picture.</summary>
    public void FloatDecor()
    {
        double seconds = DecorSeconds;
        Decor.Move(seconds, Map);
        MoveThings();
        Decor.Float(m_State.WaterLevel, seconds, DecorStaysStill);
    }

    /// <summary>The large things of the map.</summary>
    public ThingField Things => m_Things ?? throw new InvalidOperationException("Not connected yet.");

    private ThingField? m_Things;

    private void FollowThing(in DecorPush push)
    {
        Things.Follow(push, Map, m_State.WaterLevel);
        m_Map = Map.WithPlaces(Things.Places);
        Decor.Carry(Things, Map);
    }

    private void MoveThings()
    {
        if (Things.AnyMoving)
        {
            if (Things.Move(DecorSeconds).Count > 0)
            {
                m_Map = Map.WithPlaces(Things.Places);
            }

            Decor.Carry(Things, Map);
        }
    }

    /// <summary>The moment that the picture shows of everything that floats or falls, on the clock of the server.</summary>
    public double DecorSeconds => ViewTick() / Session.TickRate;

    /// <summary>In this mode loose things never move and show no damage, or they would tell who is real.</summary>
    public bool DecorStaysStill => Content.Modes[Session.ModeId].StillDecor;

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
            m_Writer.Begin(PacketType.Connect).ULong(m_ClientId).Bytes(Protocol.PasswordProof(m_Password, m_Nonce)).Text(m_Name).ULong(PlayerKey);
        }

        m_Socket.Send(m_Writer.Data, m_ServerEndPoint);
    }

    private void SendInputs()
    {
        int count = Math.Min(InputsPerPacket, m_PendingInputs.Count);
        int first = m_PendingInputs.Count - count;
        m_Writer.Begin(PacketType.Input).ULong(Session.Token)
            .UInt((uint)(Now * 1000)).UShort((ushort)Math.Clamp(PingMilliseconds, 0, ushort.MaxValue))
            .Byte(WantedPrimary).Byte(WantedSecondary).Byte(WantedMelee).Byte(WantedTeam)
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
            case PacketType.Snapshot when Status == ClientStatus.Connected:
                OnSnapshot(ref reader);
                break;
            case PacketType.Roster:
                OnRoster(ref reader);
                break;
            case PacketType.Reliable:
                foreach (byte[] content in m_Reliable.Read(ref reader))
                {
                    if (ModMessageFormat.Read(content) is ServerMessage message)
                    {
                        OnMessage(message);
                    }
                }

                break;
            case PacketType.Entities:
                OnEntities(ref reader);
                break;
            case PacketType.Kicked:
                Disconnect(DisconnectReason.Kicked);
                break;
            case PacketType.ServerClosing:
                Disconnect(reader.Bool() ? DisconnectReason.ModsChanged : DisconnectReason.ServerClosed);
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
        m_Session = session;
        m_Joined = Now;
        m_LastHeard = Now;
        Status = ClientStatus.Loading;
        // Libraries are not part of the checksum, because they are never transferred. They have to be compared one by one.
        ModContent? content = m_Cache.Find(session.ContentHash) is ModContent known && known.CSharpMods.All(mod => mod.Side == CSharpSide.Server) ? known : null;
        if (content is null || m_Transfer.Share)
        {
            m_Download = new ModDownload(m_ServerEndPoint, session.Token, session.ContentHash, m_Cache, m_Transfer, content);
        }

        if (content is not null)
        {
            FinishLoading(content);
        }
    }

    private void ContinueLoading()
    {
        if (Now - m_LastSend >= RetrySeconds)
        {
            // Without inputs yet, only to show that this client is still there.
            m_LastSend = Now;
            m_Socket.Send(
                m_Writer.Begin(PacketType.Input).ULong(Session.Token).UInt((uint)(Now * 1000)).UShort(0)
                    .Byte(WantedPrimary).Byte(WantedSecondary).Byte(WantedMelee).Byte(WantedTeam).UInt(1).Byte(0).Data,
                m_ServerEndPoint);
        }

        // With a content the world is being built, whatever the exchange with other players does.
        if (m_Content is not null || m_Download is not { Result.IsCompleted: true } download)
        {
            return;
        }

        if (download.Result.IsCompletedSuccessfully)
        {
            FinishLoading(download.Result.Result);
            return;
        }

        Exception? error = download.Result.Exception?.InnerException;
        if (error is CSharpModMissingException library)
        {
            MissingLibrary = library;
            Disconnect(DisconnectReason.LibraryMissing);
            return;
        }

        ReasonDetails = error?.Message ?? "";
        Disconnect(error is ModException ? DisconnectReason.BadMods : DisconnectReason.ConnectionLost);
    }

    private void FinishLoading(ModContent content)
    {
        if (!content.Maps.TryGetValue(Session.MapId, out m_Map))
        {
            ReasonDetails = Session.MapId;
            Disconnect(DisconnectReason.BadMods);
            return;
        }

        m_Content = content;
        m_Decor = new DecorField(m_Map, content.Decor);
        m_Things = new ThingField(m_Map);
        m_Panes = new PaneField(m_Map);
        m_State.Modifiers = MovementModifiers.None;
        if (!BuildsWorld)
        {
            EnterWorld();
        }
    }

    /// <summary>The world is ready, the server may let this player in.</summary>
    /// <param name="team">Where to begin, or 0 if the server should decide. If the team is closed by then, the server decides as well.</param>
    public void EnterWorld(byte team = 0)
    {
        if (!CanBuildWorld)
        {
            return;
        }

        Status = ClientStatus.Connected;
        if (m_Download is not null)
        {
            m_Download.Playing = true;
        }

        m_Reliable.Send(m_MessageWriter.Clear().Byte((byte)ClientMessageType.Ready).Byte(team));
    }

    private void OnMessage(ServerMessage message)
    {
        switch (message)
        {
            case RulesMessage rules:
                m_Session = Session with { MapId = rules.MapId, MaxHealth = rules.MaxHealth, Movement = rules.Movement, Match = rules.Match };
                BannedWeapons = rules.Banned;
                IsNight = rules.Night;
                Weather = rules.Weather;
                m_Shop = rules.Shop;
                StartGrenades = rules.Grenades;
                if (Map.Id != rules.MapId && Content.Maps.TryGetValue(rules.MapId, out GameMap? map))
                {
                    // Whoever draws the world notices the change by comparing the map.
                    m_Map = map;
                    m_Decor = new DecorField(map, Content.Decor);
                    m_Things = new ThingField(map);
                    m_Panes = new PaneField(map);
                    m_Remotes.Clear();
                }

                break;
            case AlarmMessage alarm:
                (Alarm, AlarmAlways) = (alarm.On, alarm.Always);
                break;
            case WaterMessage water:
                (Water, m_WaterSeconds, m_WaterTold) = (water.Phase, water.Seconds, Stopwatch.GetTimestamp());
                break;
            case PhaseMessage phase:
                Phase = phase.Name;
                break;
            case ActionsMessage actions:
                Actions = actions.Actions;
                break;
            case EntityMessage entity:
                m_Entities[entity.Id] = new RemoteEntity(entity) { BornTick = m_NewestSnapshot };
                break;
            case EntityRemovedMessage removed:
                m_Entities.Remove(removed.Id);
                break;
            case MarkerMessage marker:
                m_Markers[marker.Id] = marker;
                break;
            case BracketMessage tree:
                Bracket = tree.Bracket.Duels.Count > 0 ? tree.Bracket : null;
                break;
            case MarkerRemovedMessage removed:
                m_Markers.Remove(removed.Id);
                break;
            case DisguiseMessage disguise:
                if (disguise.Model.Length == 0)
                {
                    m_Disguises.Remove(disguise.PlayerId);
                }
                else
                {
                    m_Disguises[disguise.PlayerId] = disguise;
                }

                break;
            case SizeMessage size:
                m_Sizes[size.PlayerId] = size.Size;
                break;
            case EffectMessage effect:
                int place = m_Effects.FindIndex(running => running.Effect.Id == effect.Id);
                var begun = new RunningEffect(effect, Stopwatch.GetTimestamp());
                if (place < 0 && effect.Seconds > 0)
                {
                    m_Effects.Add(begun);
                }
                else if (place >= 0 && effect.Seconds > 0)
                {
                    m_Effects[place] = begun;
                }
                else if (place >= 0)
                {
                    m_Effects.RemoveAt(place);
                }

                break;
            case WornMessage worn:
                WornMessage[] things = [.. GetWorn(worn.PlayerId).Where(thing => thing.Part != worn.Part), .. worn.Model.Length > 0 ? new[] { worn } : []];
                if (things.Length == 0)
                {
                    m_Worn.Remove(worn.PlayerId);
                }
                else
                {
                    m_Worn[worn.PlayerId] = things;
                }

                break;
            case DecorBrokenMessage broken:
                if (broken.Index < Decor.Count)
                {
                    Decor.MarkGone(broken.Index);
                    m_Messages.Enqueue(message);
                }

                break;
            case DecorAddedMessage added:
                if (added.Type < Content.Decor.Count)
                {
                    Decor.Add(Content.Decor[added.Type], added.Position, added.Yaw);
                }

                break;
            case DecorStateMessage state:
                Decor.ApplyGone(state.Gone);
                break;
            case DecorPushedMessage pushed:
                Decor.Follow(pushed.Push(Session.TickRate), Map, m_State.WaterLevel);
                break;
            case DecorHurtMessage hurt:
                if (hurt.Index < Decor.Count && Decor[hurt.Index].Scar(hurt.Hit, hurt.Damage / (float)byte.MaxValue))
                {
                    m_Messages.Enqueue(message);
                }

                break;
            case ThingPushedMessage pushed:
                FollowThing(pushed.Way.Push(Session.TickRate));
                break;
            case ThingHurtMessage hurt:
                if (hurt.Index < Things.Count && Things[hurt.Index].Scar(hurt.Hit, hurt.FlatTires))
                {
                    m_Messages.Enqueue(message);
                }

                break;
            case VehicleWornMessage worn:
                if (worn.Index < Things.Count)
                {
                    Things[worn.Index].Wears(worn.Damage / (float)byte.MaxValue, worn.BurnsSince == 0 ? null : worn.BurnsSince / (double)Session.TickRate);
                }

                break;
            case BreachMessage breach:
                if (breach.Index < Map.Breaches.Count)
                {
                    byte[] stages = [.. Map.Breaches.Select((_, index) => index == breach.Index ? breach.Stage : index < Map.Stages.Count ? Map.Stages[index] : (byte)0)];
                    m_Map = Map.WithStages(stages);
                    m_Messages.Enqueue(message);
                }

                break;
            case BreachStateMessage breaches:
                m_Map = Map.WithStages(breaches.Stages);
                break;
            case PaneMessage pane:
                if (pane.Index < Panes.Panes.Count)
                {
                    Panes.Mark(pane.Index, pane.Stage);
                    m_Messages.Enqueue(message);
                }

                break;
            case PaneStateMessage panes:
                Panes.Apply(panes.Stages);
                break;
            case FieldClearedMessage:
                Panes.Reset();
                m_Map = Map.Original;
                Decor.Reset();
                Things.Reset();
                m_Messages.Enqueue(message);
                break;
            case KillClipPart part:
                Collect(part);
                break;
            case CosmeticsMessage cosmetics:
                m_Cosmetics[cosmetics.PlayerId] = cosmetics.Cosmetics;
                break;
            default:
                m_Messages.Enqueue(message);
                break;
        }
    }

    private void OnEntities(ref PacketReader reader)
    {
        uint tick = reader.UInt();
        int count = reader.Byte();
        for (int i = 0; i < count; i++)
        {
            ushort id = reader.UShort();
            Vector3 position = reader.Vector();
            if (!reader.Failed && m_Entities.TryGetValue(id, out RemoteEntity? entity))
            {
                entity.MoveTo(tick, position);
            }
        }
    }

    private void OnSnapshot(ref PacketReader reader)
    {
        uint tick = reader.UInt();
        uint lastInput = reader.UInt();
        uint echoedTime = reader.UInt();
        ushort heldMilliseconds = reader.UShort();
        bool alive = reader.Bool();
        uint life = reader.UInt();
        float spawnYaw = reader.Float();
        byte team = reader.Byte();
        bool isProtected = reader.Bool();
        MatchState match = MessageFormat.ReadMatch(ref reader);
        OwnStatus own = MessageFormat.ReadOwn(ref reader);
        PlayerState serverState = MessageFormat.ReadState(ref reader);
        int playerCount = reader.Byte();
        int eventCount = reader.Byte();
        bool validWeapons = serverState.Melee.Weapon < Weapons.All.Count && !serverState.Active.IsEmpty && Enumerable.Range(1, WeaponHandling.LastSlot)
            .All(slot => serverState.SlotAt(slot).IsEmpty || serverState.SlotAt(slot).Weapon < Weapons.All.Count);
        if (reader.Failed || !validWeapons)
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

        for (int i = 0; i < eventCount; i++)
        {
            GameEvent item = MessageFormat.ReadEvent(ref reader);
            // Every event arrives several times in case a packet is lost.
            if (!reader.Failed && item.EventId + EventMemory > m_NewestEventId && m_SeenEvents.Add(item.EventId))
            {
                m_NewestEventId = Math.Max(m_NewestEventId, item.EventId);
                m_Events.Enqueue(item);
            }
        }

        if (m_SeenEvents.Count > EventMemory * 2)
        {
            m_SeenEvents.RemoveWhere(id => id + EventMemory <= m_NewestEventId);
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

        Own = own;
        Alive = alive;
        SpawnYaw = spawnYaw;
        Team = team;
        Protected = isProtected;
        Match = match;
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
                reader.UShort(), TextRules.Clean(reader.Text(), TextRules.MaxPlayerNameLength + 8), reader.Byte(), reader.UShort(), reader.UShort(), reader.UShort(), reader.Bool());
        }

        byte attackers = reader.Byte();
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
        AttackingTeam = attackers;
        if (m_RosterParts.Count == parts)
        {
            Roster = m_RosterParts.OrderBy(pair => pair.Key).SelectMany(pair => pair.Value).ToList();
        }
    }

    private void Disconnect(DisconnectReason reason)
    {
        m_Download?.Dispose();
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

/// <summary>An object created by a mod, as shown on this computer.</summary>
public sealed class RemoteEntity(EntityMessage description)
{
    /// <summary>When it came into the world, in ticks of the server. 0 if it was there before this player.</summary>
    public uint BornTick { get; init; }

    private uint m_Tick;

    public EntityMessage Description { get; } = description;

    /// <summary>Last known position. The display glides there.</summary>
    public Vector3 Position { get; private set; } = description.Position;

    internal void Place(Vector3 position) => Position = position;

    internal void MoveTo(uint tick, Vector3 position)
    {
        if (tick > m_Tick)
        {
            m_Tick = tick;
            Position = position;
        }
    }
}
