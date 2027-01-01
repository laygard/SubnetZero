using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>The part of the server that mods talk to: phases, entities, zones, actions and messages.</summary>
public sealed partial class GameServer : IScriptWorld
{
    /// <summary>A new round can bring a hundred objects. They should be there at once, but without flooding slow computers.</summary>
    private const int ReliablePacketsPerTick = 6;

    private const int MaxEntities = 512;
    private const int MaxActions = 16;
    private const int MaxMarkers = 32;
    private const int EntityPacketSize = 14;
    private const double AlarmPauseSeconds = 0.25;

    private readonly Action<string> m_Log;
    private readonly Dictionary<string, double> m_ScriptSettings;
    private readonly Dictionary<ushort, Entity> m_Entities = [];

    private readonly Dictionary<string, MarkerMessage> m_Markers = [];
    private readonly Dictionary<(int, float, float), IReadOnlyList<Vector3>> m_FairPlaces = [];
    private (float Radius, IReadOnlyList<Vector3> Places)? m_TeamPlaces;

    /// <summary>Those of them that notice shots.</summary>
    private readonly List<Entity> m_Alert = [];
    private readonly List<ModAction> m_Actions = [];
    private readonly PacketWriter m_MessageWriter = new();
    private string m_PhaseName = "running";
    private uint m_PhaseEndTick;
    private ushort m_LastEntityId;

    double IScriptWorld.Time => Tick * (double)m_TickSeconds;

    int IScriptWorld.Teams => m_Mode.Teams;

    string IScriptWorld.Phase => m_PhaseName;

    IReadOnlyList<IScriptPlayer> IScriptWorld.Players => m_Sessions.Values.Where(session => session.Ready).ToList();

    IReadOnlyDictionary<string, double> IScriptWorld.Settings => m_ScriptSettings;

    public void StartPhase(string name, double seconds)
    {
        m_Phase = MatchPhase.Running;
        m_Winner = 0;
        BeginPhase(name, seconds);
    }

    public WeaponCatalog Weapons => m_Weapons;

    public bool IsBanned(string weaponId) => m_Banned.Contains(m_Weapons.NumberOf(weaponId));

    public void Banner(string text, double seconds) => SendToAll(new BannerMessage(text, (float)seconds));

    public void SetGoal(int goal) => m_Goal = (ushort)goal;

    public void Finish(ushort winner)
    {
        if (m_Phase == MatchPhase.Result)
        {
            return;
        }

        m_Phase = MatchPhase.Result;
        m_Winner = winner;
        BeginPhase("result", Settings.ResultSeconds);
        CountMatch(winner);
        m_Scripts.Raise("MatchEnd", ("winner", winner));
        ShowLastKill();
        TellEvening();
    }

    public void Restart()
    {
        if (m_ReloadAfterMatch)
        {
            // Another server with other mods takes over from here.
            ReloadRequested = true;
            return;
        }

        // Usually nothing is left, except when the host has ended the match early.
        Evening.CloseMatch();
        ForgetKills();
        m_Phase = MatchPhase.Running;
        m_Winner = 0;
        m_PhaseEndTick = 0;
        Array.Clear(m_TeamKills);
        m_Left.Clear();
        ClearField();
        ApplySettings();
        ThrowSky();
        ChooseNextMap();
        TellSky();
        foreach (Session session in m_Sessions.Values)
        {
            session.MovedByHost = false;
        }

        BalanceBetweenRounds();

        m_RosterChanged = true;
        foreach (Entity entity in m_Entities.Values.ToList())
        {
            entity.Remove();
        }

        foreach (string marker in m_Markers.Keys.ToList())
        {
            RemoveMarker(marker);
        }

        foreach (Session session in m_Sessions.Values)
        {
            session.Kills = 0;
            session.Deaths = 0;
            session.Alive = false;
        }

        m_Scripts.Raise("MatchStart");
        if (m_Mode.Respawn)
        {
            foreach (Session session in m_Sessions.Values.Where(session => session.Ready))
            {
                Spawn(session);
            }
        }
    }

    int IScriptWorld.GetTeamScore(int team) => team is 1 or 2 ? m_TeamKills[team] : 0;

    void IScriptWorld.AddTeamScore(int team, int points)
    {
        if (team is 1 or 2)
        {
            m_TeamKills[team] = Math.Clamp(m_TeamKills[team] + points, 0, ushort.MaxValue);
        }
    }

    ScriptHit IScriptWorld.Raycast(Vector3 origin, Vector3 direction, float range, IScriptPlayer? ignore)
    {
        (float distance, ushort player) = HitTest.Raycast(m_Map, origin, direction, range, m_Sessions.Values
            .Where(session => session.Alive && session != ignore)
            .Select(session => PoseOf(session)).ToList());
        return new ScriptHit(origin + (direction * distance), distance, m_Sessions.Values.FirstOrDefault(session => session.PlayerId == player));
    }

    IScriptEntity? IScriptWorld.Spawn(EntityDescription description) => CreateEntity(description, fromScript: true);

    private Entity? CreateEntity(EntityDescription description, bool fromScript = false)
    {
        if (m_Entities.Count >= MaxEntities)
        {
            return null;
        }

        do
        {
            m_LastEntityId = m_LastEntityId == ushort.MaxValue ? (ushort)1 : (ushort)(m_LastEntityId + 1);
        }
        while (m_Entities.ContainsKey(m_LastEntityId));

        var entity = new Entity(this, m_LastEntityId, description)
        {
            FromScript = fromScript,
            ExpireTick = Tick + (uint)Math.Ceiling(description.Lifetime * Settings.TickRate),
        };
        m_Entities[entity.Id] = entity;
        if (description.Senses > 0)
        {
            m_Alert.Add(entity);
        }

        SendToAll(entity.Describe());
        return entity;
    }

    (Vector3 Center, Vector3 Size)? IScriptWorld.FindZone(string name) => m_Map.Zones.FirstOrDefault(zone => zone.Name == name) is MapZone zone
        ? ((zone.Bounds.Min + zone.Bounds.Max) / 2, zone.Bounds.Max - zone.Bounds.Min) : null;

    IReadOnlyList<(Vector3 Center, Vector3 Size)> IScriptWorld.FindZones(string name) => m_Map.Zones.Where(zone => zone.Name == name)
        .Select(zone => ((zone.Bounds.Min + zone.Bounds.Max) / 2, zone.Bounds.Max - zone.Bounds.Min)).ToList();

    public IReadOnlyList<Vector3> FindFairPlaces(int count, float distance, float radius)
    {
        if (!m_FairPlaces.TryGetValue((count, distance, radius), out IReadOnlyList<Vector3>? places))
        {
            PrepareWays();
            m_FairPlaces[(count, distance, radius)] = places = FairPlaces.Find(m_Map, m_Grid, count, distance, radius);
        }

        return places;
    }

    public IReadOnlyList<Vector3> FindTeamPlaces(float radius)
    {
        if (m_TeamPlaces is not { } known || known.Radius != radius)
        {
            PrepareWays();
            m_TeamPlaces = known = (radius, TeamPlaces.Find(m_Map, m_Grid, radius));
        }

        return known.Places;
    }

    /// <summary>What is marked at the moment.</summary>
    public IReadOnlyCollection<MarkerMessage> Markers => m_Markers.Values;

    public bool SetMarker(string id, MarkerDescription marker)
    {
        var message = new MarkerMessage(
            TextRules.Clean(id, 60), marker.Position, marker.Radius, TextRules.Clean(marker.Color, 9), marker.Label, marker.Status)
        {
            Player = marker.Player,
            Arrow = marker.Arrow,
        };
        if (marker.Player != 0)
        {
            // Every computer knows where the player is. The place of the first moment is only for guests who do not see anybody yet.
            message = message with { Position = m_Markers.GetValueOrDefault(message.Id) is { } same && same.Player == marker.Player ? same.Position : marker.Position };
        }

        if (!m_Markers.TryGetValue(message.Id, out MarkerMessage? old) && m_Markers.Count >= MaxMarkers)
        {
            return false;
        }

        // Scripts may call it all the time, only changes are worth a message.
        if (message != old)
        {
            m_Markers[message.Id] = message;
            SendToAll(message);
        }

        return true;
    }

    public void RemoveMarker(string id)
    {
        id = TextRules.Clean(id, 60);
        if (m_Markers.Remove(id))
        {
            SendToAll(new MarkerRemovedMessage(id));
        }
    }

    private BracketDescription? m_Bracket;

    public void SetBracket(BracketDescription? bracket)
    {
        // Scripts may call it all the time, only changes are worth a message.
        if (bracket is null ? m_Bracket is null : m_Bracket is not null && bracket.Open == m_Bracket.Open
            && bracket.Players.SequenceEqual(m_Bracket.Players) && bracket.Duels.SequenceEqual(m_Bracket.Duels))
        {
            return;
        }

        m_Bracket = bracket;
        SendToAll(new BracketMessage(bracket ?? new BracketDescription([], [], false)));
    }

    /// <summary>Where things float at the moment, for tests that run faster than a client.</summary>
    internal IReadOnlyList<Vector3> HoveringPlaces => m_Entities.Values.Where(entity => entity.Description.Hovers).Select(entity => entity.Position).ToList();

    public IReadOnlyList<Vector3> FindPlaces(int count, float distance, string? zone = null)
    {
        PrepareWays();
        if (zone is not null)
        {
            return FindPlacesIn(zone, count, distance);
        }

        IReadOnlyList<Vector3> places = m_Grid.Places;
        if (Plan is not null)
        {
            float water = WaterWithin(SpawnAheadSeconds) - DampMeters;
            places = places.Where(place => place.Y > water).ToList();
        }

        var found = new List<Vector3>();
        // With too many wishes for a small map the distance shrinks.
        for (float apart = distance; found.Count < count && places.Count > 0; apart = apart < 0.5f ? 0 : apart * 0.6f)
        {
            for (int i = 0; i < count * 12 && found.Count < count; i++)
            {
                Vector3 place = places[m_Random.Next(places.Count)];
                if (found.All(other => Vector3.Distance(other, place) >= apart))
                {
                    found.Add(place);
                }
            }
        }

        return found;
    }

    /// <summary>
    /// A zone is small, so every place is looked at once. There may be fewer than wanted. A player finds hold with one foot on the edge
    /// of a box, but what a script puts there may be small and would stand in the air beside it.
    /// </summary>
    private List<Vector3> FindPlacesIn(string name, int count, float distance)
    {
        List<Aabb> zones = m_Map.Zones.Where(zone => zone.Name == name).Select(zone => zone.Bounds).ToList();
        Vector3[] places = m_Grid!.Places
            .Where(place => zones.Any(zone => Vector3.Clamp(place, zone.Min, zone.Max) == place) && HasGroundAround(place)).ToArray();
        m_Random.Shuffle(places);
        var found = new List<Vector3>();
        foreach (Vector3 place in places)
        {
            if (found.Count >= count)
            {
                break;
            }

            if (distance <= 0 || found.All(other => Vector3.Distance(other, place) >= distance))
            {
                found.Add(place);
            }
        }

        return found;

        // As far as half the distance to the next place, so that one can also walk from one to the other.
        bool HasGroundAround(Vector3 place)
        {
            const float around = NavGrid.CellSize / 2;
            return new[] { -around, around }.All(x => new[] { -around, around }.All(z =>
                !m_Map.IsFree(new Aabb(place + new Vector3(x - 0.05f, -0.3f, z - 0.05f), place + new Vector3(x + 0.05f, 0, z + 0.05f)))));
        }
    }

    void IScriptWorld.PlaySoundAt(string file, Vector3 position, float distance) => SendToAll(new SoundAtMessage(file, position, distance));

    void IScriptWorld.DrawLine(Vector3 from, Vector3 to, string color, double seconds) =>
        SendToAll(new LineMessage(from, to, TextRules.Clean(color, 9), (float)seconds));

    int? IScriptWorld.RegisterAction(string id, string nameKey, string defaultKey)
    {
        int index = m_Actions.FindIndex(action => action.Id == id);
        if (index >= 0)
        {
            return index;
        }

        if (m_Actions.Count >= MaxActions)
        {
            return null;
        }

        m_Actions.Add(new ModAction(TextRules.Clean(id, 60), TextRules.Clean(nameKey, 60), TextRules.Clean(defaultKey, 12)));
        SendToAll(new ActionsMessage(m_Actions.ToList()));
        return m_Actions.Count - 1;
    }

    void IScriptWorld.Log(string modId, string text) => m_Log($"[{modId}] {text}");

    private void BeginPhase(string name, double seconds)
    {
        m_PhaseName = name;
        SendToAll(new PhaseMessage(name));
        FollowCharge(name);
        m_PhaseEndTick = seconds > 0 ? Tick + (uint)Math.Ceiling(Math.Min(seconds, 86400) * Settings.TickRate) : 0;
        // Null while the scripts are being loaded for the first time.
        m_Scripts?.Raise("PhaseChanged", ("phase", name), ("seconds", seconds));
    }

    private void UpdatePhase()
    {
        if (m_PhaseEndTick != 0 && Tick >= m_PhaseEndTick)
        {
            m_PhaseEndTick = 0;
            m_Scripts.Raise("PhaseEnded", ("phase", m_PhaseName));
        }
    }

    private void NotifyActions(Session session, ushort held)
    {
        ushort changed = (ushort)(session.HeldActions ^ held);
        session.HeldActions = held;
        for (int i = 0; changed != 0 && i < m_Actions.Count; i++)
        {
            if ((changed & (1 << i)) != 0)
            {
                m_Scripts.Raise((held & (1 << i)) != 0 ? "ActionPressed" : "ActionReleased", ("player", session), ("action", m_Actions[i].Id));
            }
        }
    }

    private void UpdateZones()
    {
        if (m_Map.Zones.Count == 0 || !(m_Scripts.HasHandlers("ZoneEntered") || m_Scripts.HasHandlers("ZoneLeft")))
        {
            return;
        }

        foreach (Session session in m_Sessions.Values)
        {
            foreach (MapZone zone in m_Map.Zones)
            {
                bool inside = session.Alive && zone.Bounds.Overlaps(session.State.Bounds);
                if (inside ? session.Zones.Add(zone.Name) : session.Zones.Remove(zone.Name))
                {
                    m_Scripts.Raise(inside ? "ZoneEntered" : "ZoneLeft", ("player", session), ("zone", zone.Name));
                }
            }
        }
    }

    private void MoveEntities()
    {
        foreach (Entity entity in m_Entities.Values.ToList())
        {
            if (Tick >= entity.ExpireTick)
            {
                entity.Remove();
                continue;
            }

            entity.HitWall = false;
            if (entity.Stuck)
            {
                continue;
            }

            entity.Velocity += new Vector3(0, -Movement.Gravity * entity.Description.Gravity * m_TickSeconds, 0);
            Vector3 way = entity.Velocity * m_TickSeconds;
            float length = way.Length();
            bool blocked = false;
            if (length > 1e-5f)
            {
                Vector3 direction = way / length;
                // From the middle to the edge, so objects do not sink into walls.
                float edge = Vector3.Dot(Vector3.Abs(direction), entity.Description.Size / 2);
                (float distance, Vector3 normal) = m_Map.FirstHit(entity.Position, direction, length + edge) ?? (length + edge, Vector3.Zero);
                blocked = distance < length + edge;
                float step = blocked ? Math.Max(0, distance - edge - 0.01f) : length;
                entity.Moved |= step > 0.001f;
                entity.SetPosition(entity.Position + (direction * step));
                if (blocked)
                {
                    entity.HitWall = true;
                    entity.Velocity = Bounce(entity.Velocity, normal, entity.Description.Bounce);
                }
            }

            NotifyTouches(entity, blocked);
        }
    }

    /// <summary>Tells scripts about a shot or an explosion close to objects that can notice something.</summary>
    /// <param name="to">End of the way of a bullet, or the same place as <paramref name="from"/> for an explosion.</param>
    /// <param name="reach">Meters around the way in which an object counts as hit, for example of an explosion.</param>
    private void AlarmEntities(Session? cause, Vector3 from, Vector3 to, float reach = 0)
    {
        if (m_Alert.Count == 0 || !m_Scripts.HasHandlers("EntityAlarmed"))
        {
            return;
        }

        foreach (Entity entity in m_Alert.ToList())
        {
            // A script may have taken it away because of the one before.
            if (!entity.Exists)
            {
                continue;
            }

            Vector3 way = to - from;
            float share = way.LengthSquared() < 1e-6f ? 0 : Math.Clamp(Vector3.Dot(entity.Position - from, way) / way.LengthSquared(), 0, 1);
            Vector3 nearest = from + (way * share);
            float distance = Vector3.Distance(nearest, entity.Position);
            if (distance > Math.Max(entity.Description.Senses, reach))
            {
                continue;
            }

            Vector3 half = entity.Description.Size / 2;
            bool hit = distance < reach || new Aabb(entity.Position - half, entity.Position + half).Intersect(from, way) is { Near: <= 1, Far: >= 0 };
            // One bullet after the other is one fright, but a hit always counts.
            if (!hit && Tick < entity.CalmTick)
            {
                continue;
            }

            entity.CalmTick = Tick + (uint)(AlarmPauseSeconds * Settings.TickRate);
            m_Scripts.Raise("EntityAlarmed", ("entity", entity), ("player", cause), ("position", nearest), ("distance", distance), ("hit", hit));
        }
    }

    private static Vector3 Bounce(Vector3 velocity, Vector3 normal, float bounce)
    {
        if (bounce <= 0)
        {
            return Vector3.Zero;
        }

        Vector3 reflected = Vector3.Reflect(velocity, normal);
        // Loses more in the direction of the surface than along it. Slow objects come to rest.
        Vector3 away = normal * Vector3.Dot(reflected, normal);
        Vector3 result = (away * bounce) + ((reflected - away) * MathF.Min(1, bounce + 0.3f));
        return result.Length() < 0.6f && normal.Y > 0.5f ? Vector3.Zero : result;
    }

    private void NotifyTouches(Entity entity, bool blocked)
    {
        if (!entity.FromScript || !m_Scripts.HasHandlers("EntityTouched"))
        {
            return;
        }

        Vector3 half = entity.Description.Size / 2;
        var bounds = new Aabb(entity.Position - half, entity.Position + half);
        foreach (Session session in m_Sessions.Values)
        {
            bool touching = session.Alive && session.State.Bounds.Overlaps(bounds);
            if (!touching)
            {
                entity.Touching.Remove(session.PlayerId);
            }
            else if (entity.Touching.Add(session.PlayerId))
            {
                m_Scripts.Raise("EntityTouched", ("entity", entity), ("player", session));
                // Taken away by a script: nobody else can touch it in this tick.
                if (!entity.Exists)
                {
                    return;
                }
            }
        }

        bool landed = blocked && !entity.Blocked;
        entity.Blocked = blocked;
        if (landed && entity.Exists)
        {
            m_Scripts.Raise("EntityTouched", ("entity", entity), ("player", null));
        }
    }

    private void SendEntities()
    {
        List<Entity> moved = m_Entities.Values.Where(entity => entity.Moved).ToList();
        for (int start = 0; start < moved.Count;)
        {
            int count = Math.Min(moved.Count - start, (Protocol.MaxPacketSize - 16) / EntityPacketSize);
            m_Writer.Begin(PacketType.Entities).UInt(Tick).Byte((byte)count);
            foreach (Entity entity in moved.GetRange(start, count))
            {
                m_Writer.UShort(entity.Id).Vector(entity.Position);
                entity.Moved = false;
            }

            foreach (Session session in m_Sessions.Values.Where(session => session.Ready && !session.IsBot))
            {
                Send(m_Writer, session.EndPoint);
            }

            start += count;
        }
    }

    private void OnReliable(Session session, ref PacketReader reader)
    {
        session.LastHeard = System.Diagnostics.Stopwatch.GetTimestamp();
        foreach (byte[] data in session.Reliable.Read(ref reader))
        {
            var message = new PacketReader(data);
            switch ((ClientMessageType)message.Byte())
            {
                case ClientMessageType.Ready when !session.Ready:
                    ChooseFirstTeam(session, message.Byte());
                    Welcome(session);
                    break;
                case ClientMessageType.Cosmetics:
                    Cosmetics cosmetics = ModMessageFormat.ReadCosmetics(ref message);
                    if (!message.Failed)
                    {
                        session.Cosmetics = cosmetics;
                    }

                    break;
                case ClientMessageType.Buy when session.Ready:
                    string wanted = message.Text();
                    if (!message.Failed)
                    {
                        Buy(session, wanted);
                    }

                    break;
                case ClientMessageType.Drop when session.Ready && session.Alive && m_Mode.Drops && !session.State.Frozen:
                    Drop(session, session.State.ActiveSlot, thrown: true);
                    break;
                case ClientMessageType.Grenades:
                    byte[] grenades = message.Bytes(Math.Min((int)message.Byte(), GrenadeSet.Most));
                    if (!message.Failed)
                    {
                        session.WantedGrenades = grenades;
                    }

                    break;
                case ClientMessageType.KillCam:
                    session.KillCam = (KillCamWish)Math.Min(message.Byte(), (byte)KillCamWish.Full);
                    break;
                case ClientMessageType.KillCamSkipped:
                    SkipKillCam(session);
                    break;
                case ClientMessageType.MenuSelected:
                    int menu = message.Int();
                    int item = message.Byte();
                    if (!message.Failed && session.Ready)
                    {
                        m_Scripts.MenuSelected(session, menu, item);
                    }

                    break;
            }
        }
    }

    /// <summary>The client has loaded everything. It gets the current state of the world and starts to play.</summary>
    private void Welcome(Session session)
    {
        if (!m_Started)
        {
            m_Early.Add(session);
            SendTo(session, new PhaseMessage("loading"));
            return;
        }

        session.Ready = true;
        SendTo(session, DescribeRules());
        SendTo(session, new PhaseMessage(m_PhaseName));
        TellWater(session);
        TellAlarm(session);
        foreach (Smoke smoke in m_Smokes.Where(smoke => smoke.EndTick > Tick))
        {
            SendTo(session, new SmokeMessage(smoke.Position, smoke.Radius, (smoke.EndTick - Tick) * m_TickSeconds));
        }

        foreach (FireArea fire in m_Fires)
        {
            SendTo(session, new FireMessage(fire.Position, fire.Radius, (fire.EndTick - Tick) * m_TickSeconds));
        }

        SendDecor(session);
        SendBreaches(session);
        SendThings(session);
        SendPanes(session);
        if (m_Actions.Count > 0)
        {
            SendTo(session, new ActionsMessage(m_Actions.ToList()));
        }

        foreach (Entity entity in m_Entities.Values)
        {
            SendTo(session, entity.Describe());
        }

        foreach (MarkerMessage marker in m_Markers.Values)
        {
            SendTo(session, marker);
        }

        if (m_Bracket is not null)
        {
            SendTo(session, new BracketMessage(m_Bracket));
        }

        foreach (Session other in m_Sessions.Values.Where(other => other.Shown != Cosmetics.Default))
        {
            SendTo(session, new CosmeticsMessage(other.PlayerId, other.Shown));
        }

        foreach (Session other in m_Sessions.Values)
        {
            if (other.Costume is DisguiseMessage disguise)
            {
                SendTo(session, disguise);
            }

            foreach (WornMessage worn in other.Worn.Values)
            {
                SendTo(session, worn);
            }

            if (other.State.Effects.Size != 1)
            {
                SendTo(session, new SizeMessage(other.PlayerId, other.State.Effects.Size));
            }
        }

        m_Scripts.Raise("PlayerJoin", ("player", session), ("returned", session.Returned));
        if (m_Phase == MatchPhase.Running && m_Mode.Respawn && !session.Alive)
        {
            Spawn(session);
        }
    }

    private void SendReliable()
    {
        foreach (Session session in m_Sessions.Values.Where(session => !session.IsBot))
        {
            for (int i = 0; i < ReliablePacketsPerTick && session.Reliable.Write(m_Writer.Begin(PacketType.Reliable)); i++)
            {
                Send(m_Writer, session.EndPoint);
            }
        }
    }

    private void SendTo(Session session, ServerMessage message)
    {
        if (!session.IsBot)
        {
            session.Reliable.Send(ModMessageFormat.Write(m_MessageWriter, message));
        }
    }

    private void SendToAll(ServerMessage message)
    {
        if (message is ExplosionMessage blast)
        {
            m_ReplayBlasts.Enqueue(new KillClipBlast(Tick, blast.Position, blast.Radius));
        }

        foreach (Session session in m_Sessions.Values.Where(session => session.Ready))
        {
            SendTo(session, message);
        }
    }

    private sealed class Entity(GameServer server, ushort id, EntityDescription description) : IScriptEntity
    {
        public readonly EntityDescription Description = description;
        public readonly HashSet<ushort> Touching = [];
        public uint ExpireTick;

        /// <summary>Until then shots close by do not count again.</summary>
        public uint CalmTick;
        public bool FromScript;
        public bool Moved;
        public bool Blocked;

        /// <summary>Has touched a wall in this tick.</summary>
        public bool HitWall;

        /// <summary>Stays where it is.</summary>
        public bool Stuck;

        public ushort Id { get; } = id;
        public Vector3 Velocity { get; set; } = description.Velocity;
        public Vector3 Position { get; private set; } = description.Position;
        public bool Exists => server.m_Entities.GetValueOrDefault(Id) == this;

        Vector3 IScriptEntity.Position
        {
            get => Position;
            set
            {
                Position = value;
                Moved = true;
            }
        }

        public void SetPosition(Vector3 position) => Position = position;

        public EntityMessage Describe() => new(
            Id, Description.Shape, Description.Model ?? "", Description.Size, TextRules.Clean(Description.Color, 9), Position, Description.Rotation) { Hovers = Description.Hovers };

        public void Remove()
        {
            if (Exists)
            {
                server.m_Entities.Remove(Id);
                server.m_Alert.Remove(this);
                server.SendToAll(new EntityRemovedMessage(Id));
            }
        }
    }
}
