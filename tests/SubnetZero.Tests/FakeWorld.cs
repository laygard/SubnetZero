using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Tests;

/// <summary>A match without network and without waiting. Whole matches of a mode run in milliseconds.</summary>
internal sealed class FakeWorld : IScriptWorld
{
    private const double StepSeconds = 1 / 64.0;

    private readonly ScriptHost m_Scripts;
    private readonly List<FakePlayer> m_Players = [];
    private readonly int[] m_Scores = new int[3];
    private double m_PhaseEnd;
    private ushort m_NextEntity = 1;

    private readonly DecorField m_Decor;

    /// <param name="decor">Kinds of decoration, each three meters away from the one before.</param>
    public FakeWorld(string modeId, Dictionary<string, double>? settings = null, IEnumerable<string>? decor = null)
    {
        Content = TestMatch.BaseContent;
        string things = string.Join(",", (decor ?? []).Select((type, i) => $$"""{ "type": "{{type}}", "position": [{{i * 3}}, 0, -40] }"""));
        m_Decor = new DecorField(GameMap.Parse("test", $$"""{ "boxes": [], "spawns": [{ "position": [0, 0, 0], "yaw": 0 }], "decor": [{{things}}] }"""), Content.Decor);
        GameModeInfo mode = Content.Modes[modeId];
        Teams = mode.Teams;
        Settings = mode.Settings.ToDictionary(setting => setting.Id, setting => settings?.GetValueOrDefault(setting.Id, setting.Default) ?? setting.Default);
        Settings["max_health"] = 100;
        Settings["bot_skill"] = 1;
        Settings["grenades"] = mode.CommonSettings.Single(rule => rule.Id == "grenades").Default;
        m_Scripts = new ScriptHost(this, [Content.ReadModeScript(mode)]);
        Raise("MatchStart");
    }

    public ModContent Content { get; }
    public List<string> Errors { get; } = [];
    public List<string> Banners { get; } = [];
    public List<FakeEntity> Entities { get; } = [];
    public ushort? Winner { get; private set; }
    public double Time { get; private set; }
    public int Teams { get; }
    public string Phase { get; private set; } = "";
    public IReadOnlyList<IScriptPlayer> Players => m_Players;
    public Dictionary<string, double> Settings { get; }
    IReadOnlyDictionary<string, double> IScriptWorld.Settings => Settings;
    public WeaponCatalog Weapons => Content.Weapons;
    public HashSet<string> Banned { get; } = [];

    public FakePlayer Join(string name, byte team, bool returned = false)
    {
        var player = new FakePlayer(this, (ushort)(m_Players.Select(other => (int)other.Id).DefaultIfEmpty().Max() + 1), name) { Team = team };
        m_Players.Add(player);
        Raise("PlayerJoin", ("player", player), ("returned", returned));
        return player;
    }

    public FakePlayer JoinBot(string name)
    {
        var player = new FakePlayer(this, (ushort)(m_Players.Select(other => (int)other.Id).DefaultIfEmpty().Max() + 1), name) { Team = 1, IsBot = true };
        m_Players.Add(player);
        Raise("PlayerJoin", ("player", player), ("returned", false));
        return player;
    }

    public void Leave(FakePlayer player)
    {
        Raise("PlayerLeave", ("player", player));
        m_Players.Remove(player);
        m_Scripts.ForgetPlayer(player);
    }

    public void Run(double seconds)
    {
        for (double end = Time + seconds; Time < end;)
        {
            Time += StepSeconds;
            if (m_PhaseEnd > 0 && Time >= m_PhaseEnd)
            {
                m_PhaseEnd = 0;
                Raise("PhaseEnded", ("phase", Phase));
            }

            m_Scripts.Tick();
        }
    }

    public void RunUntilPhase(string phase, double timeout = 400)
    {
        double end = Time + timeout;
        while (Phase != phase)
        {
            Check.That(Time < end, $"phase '{phase}' does not start, still '{Phase}'. {string.Join("; ", Errors)}");
            Run(StepSeconds);
        }
    }

    public void Kill(FakePlayer victim, FakePlayer? killer, string? weapon = "base:rifle_allround")
    {
        victim.Alive = false;
        Raise("PlayerDeath", ("victim", victim), ("killer", killer), ("weapon", weapon), ("headshot", false));
    }

    /// <summary>Returns the damage the scripts let through.</summary>
    public double Hit(FakePlayer victim, FakePlayer? attacker, string weapon, double damage) => m_Scripts.RaiseChangeable(
        "PlayerDamage", [("victim", victim), ("attacker", attacker), ("damage", damage), ("weapon", weapon), ("headshot", false)], "damage") ?? 0;

    public void Use(FakePlayer player) => Raise("UsePressed", ("player", player));

    public void Act(FakePlayer player, string action, bool pressed = true) => Raise(pressed ? "ActionPressed" : "ActionReleased", ("player", player), ("action", action));

    public void Fire(FakePlayer player, string weapon) => Raise("WeaponFired", ("player", player), ("weapon", weapon));

    public void Choose(FakePlayer player, int item) => m_Scripts.MenuSelected(player, player.OpenMenu, item);

    public void Enter(FakePlayer player, string zone) => Raise("ZoneEntered", ("player", player), ("zone", zone));

    public void Touch(FakePlayer player, FakeEntity entity) => Raise("EntityTouched", ("entity", entity), ("player", player));

    public bool MayBuy(FakePlayer player, string id) => player.ShopOpen
        && m_Scripts.RaiseChangeable("BuyRequest", [("player", player), ("id", id), ("price", 1)], "price") is not null;

    public void StartPhase(string name, double seconds)
    {
        Phase = name;
        m_PhaseEnd = seconds > 0 ? Time + seconds : 0;
        Raise("PhaseChanged", ("phase", name), ("seconds", seconds));
    }

    public void Finish(ushort winner)
    {
        Winner = winner;
        StartPhase("result", 10);
    }

    public void Restart()
    {
        Array.Clear(m_Scores);
        m_Players.ForEach(player => player.Alive = false);
        Raise("MatchStart");
    }

    public int GetTeamScore(int team) => m_Scores[team];

    public void AddTeamScore(int team, int points) => m_Scores[team] += points;

    public int Attackers { get; private set; } = 2;

    public void SetAttackers(int team) => Attackers = team;

    /// <summary>Nothing but a floor at height 0.</summary>
    public ScriptHit Raycast(Vector3 origin, Vector3 direction, float range, IScriptPlayer? ignore)
    {
        float distance = origin.Y > 0 && direction.Y < 0 ? MathF.Min(range, origin.Y / -direction.Y) : range;
        return new ScriptHit(origin + (direction * distance), distance, null);
    }

    public IScriptEntity Spawn(EntityDescription description)
    {
        var entity = new FakeEntity(this, m_NextEntity++) { Position = description.Position };
        Entities.Add(entity);
        return entity;
    }

    public bool IsBanned(string weaponId) => Banned.Contains(weaponId);

    public IReadOnlyList<(string Id, string NameKey)> Maps => [];

    public bool SetNextMap(string id) => false;

    public void ApplySettings()
    {
    }

    public void Kick(IScriptPlayer player)
    {
    }

    public (Vector3 Center, Vector3 Size)? FindZone(string name) => (Vector3.Zero, Vector3.One);

    /// <summary>Places for a hill. Empty for a map without any.</summary>
    public List<Vector3> HillZones { get; } = [];

    public IReadOnlyList<(Vector3 Center, Vector3 Size)> FindZones(string name) => name != "hill" ? [] : HillZones.Select(place => (place, Vector3.One)).ToList();

    public IReadOnlyList<Vector3> FindFairPlaces(int count, float distance, float radius) => Enumerable.Range(0, count).Select(i => new Vector3(i * 30, 0, 0)).ToList();

    /// <summary>Where the teams are at home.</summary>
    public static readonly Vector3[] Homes = [new(-30, 0, 0), new(30, 0, 0)];

    public IReadOnlyList<Vector3> FindTeamPlaces(float radius) => Homes;

    public Dictionary<string, MarkerDescription> Markers { get; } = [];

    public bool SetMarker(string id, MarkerDescription marker)
    {
        Markers[id] = marker;
        return true;
    }

    public BracketDescription? Bracket { get; private set; }

    public void SetBracket(BracketDescription? bracket) => Bracket = bracket;

    public void RemoveMarker(string id) => Markers.Remove(id);

    public List<string> Sounds { get; } = [];

    public void PlaySoundAt(string file, Vector3 position, float distance) => Sounds.Add(Content.Locate(file));

    public void DrawLine(Vector3 from, Vector3 to, string color, double seconds)
    {
    }

    public void Banner(string text, double seconds) => Banners.Add(text);

    public void SetGoal(int goal)
    {
    }

    public float Water { get; set; } = float.NegativeInfinity;

    public float WaterWithin(float seconds) => Water;

    public void ClearField()
    {
        DroppedWeapons.Clear();
        m_Decor.Reset();
    }

    public IReadOnlyList<DecorInfo> DecorTypes => Content.Decor;

    public IReadOnlyList<ScriptDecor> Decor => Enumerable.Range(0, m_Decor.Count).Select(Describe).ToList();

    public ScriptDecor? FindDecor(Vector3 origin, Vector3 direction, float range, float margin) =>
        m_Decor.FindAlong(origin, direction, range, margin) is [(_, int first), ..] ? Describe(first) : null;

    public int? AddDecor(string type, Vector3 position, float yaw) => m_Decor.Add(Content.Decor.First(entry => entry.Id == type), position, yaw * MathF.PI / 180);

    public bool BreakDecor(int id, Vector3 direction, IScriptPlayer? player) => RemoveDecor(id);

    public bool RemoveDecor(int id) => m_Decor.Take(id).Count > 0;

    public void RestoreDecor(int id) => m_Decor.Restore(id);

    /// <summary>A bullet touches a piece. Returns the damage the scripts let through.</summary>
    public double HitDecor(FakePlayer player, int id, double damage = 10) => m_Scripts.RaiseChangeable(
        "DecorDamage", [("player", player), ("id", id), ("type", m_Decor[id].Type.Id), ("position", m_Decor[id].Position), ("damage", damage), ("weapon", "base:smg_compact")], "damage") ?? 0;

    private ScriptDecor Describe(int id) => new(
        id, m_Decor[id].Type.Id, m_Decor[id].Position, m_Decor[id].Yaw * 180 / MathF.PI, m_Decor[id].Gone, m_Decor[id].Carried.Count > 0);

    public List<string> DroppedWeapons { get; } = [];

    /// <summary>A long row, so that every place is different.</summary>
    public IReadOnlyList<Vector3> FindPlaces(int count, float distance, string? zone = null) => Enumerable.Range(0, count).Select(i => new Vector3(i * 3, 0, 40)).ToList();

    public bool DropWeapon(string weaponId, Vector3 position)
    {
        DroppedWeapons.Add(weaponId);
        return true;
    }

    public void Explode(Vector3 position, float radius, int damage, IScriptPlayer? owner)
    {
        foreach (FakePlayer player in m_Players.Where(player => player.Alive && Vector3.Distance(player.Position, position) < radius / 2).ToList())
        {
            Kill(player, null, null);
        }
    }

    public int? RegisterAction(string id, string nameKey, string defaultKey) => 0;

    public void Log(string modId, string text) => Errors.Add(text);

    private void Raise(string name, params (string, object?)[] values) => m_Scripts.Raise(name, values);

    internal sealed class FakeEntity(FakeWorld world, ushort id) : IScriptEntity
    {
        public ushort Id => id;
        public bool Exists => world.Entities.Contains(this);
        public Vector3 Position { get; set; }
        public Vector3 Velocity { get; set; }

        public void Remove() => world.Entities.Remove(this);
    }

    internal sealed class FakePlayer(FakeWorld world, ushort id, string name) : IScriptPlayer
    {
        public ushort Id => id;
        public string Name => name;
        public byte Team { get; set; }
        public bool Alive { get; set; }
        public int Health { get; set; }
        public int Kills { get; set; }
        public int Deaths { get; set; }
        public Vector3 Position { get; set; }
        public Vector3 Velocity { get; set; }
        public float Yaw { get; set; }
        public float Pitch { get; set; }
        public bool OnGround => true;
        public bool Crouching => false;
        public MovementModifiers Modifiers { get; set; } = MovementModifiers.None;
        public string Weapon => "base:knife";
        public int Armor { get; set; }
        public bool Helmet { get; set; }
        public int Money { get; set; }
        public bool Frozen { get; set; }
        public bool Using { get; set; }
        public bool ShopOpen { get; set; }
        public string SpawnGroup { get; set; } = "";
        public ISet<string> Items { get; } = new HashSet<string>();

        /// <summary>How often the player started with an empty inventory.</summary>
        public int FreshStarts { get; private set; }

        public bool IsBot { get; set; }

        public Vector3? Goal { get; private set; }

        public void GoTo(Vector3? position, float radius, bool use, bool hold, bool hurry) => Goal = position;

        /// <summary>What a script has decided for this bot, or null.</summary>
        public int? Skill { get; private set; }

        public void SetSkill(int? level) => Skill = level;

        public bool Buy(string id) => world.MayBuy(this, id);

        /// <summary>The weapon a script has given since the last fresh start, or null.</summary>
        public string? Given { get; private set; }

        public bool Give(string weaponId)
        {
            Given = weaponId;
            return true;
        }

        /// <summary>What a script has decided for this player, or null.</summary>
        public IReadOnlyList<string>? Loadout { get; private set; }

        public string? Figure { get; private set; }

        public void SetLoadout(IReadOnlyList<string>? weapons) => Loadout = weapons;

        public void SetFigure(string? character) => Figure = character;

        public void ResetInventory()
        {
            Items.Clear();
            Given = null;
        }

        public void Refill()
        {
        }

        public void Relocate() => Frozen = false;

        public void Bench() => Alive = false;

        public void Hurt(int damage, IScriptPlayer? attacker) => Health -= damage;

        public void HoldRespawn(double seconds)
        {
        }

        public void Respawn()
        {
            Alive = true;
            Costume = null;
            Effects.Clear();
            Frozen = false;
            FreshStarts++;
            Items.Clear();
            world.Raise("PlayerSpawn", ("player", this));
        }

        /// <summary>Everything the player was told, in order.</summary>
        public List<string> Texts { get; } = [];

        public Dictionary<string, string> HudLines { get; } = [];
        public string? Costume { get; private set; }
        public bool Covered { get; private set; }

        public void Disguise(string? model, Vector3 size) => Costume = model;

        public bool Disguised => Costume is not null;

        public Dictionary<string, WornDescription> Worn { get; } = [];

        public Vector3? SpawnNear { get; set; }

        public Dictionary<string, EffectDescription> Effects { get; } = [];

        public Vector3? DetourTo { get; private set; }

        public void SetEffect(string id, EffectDescription? effect)
        {
            Effects.Remove(id);
            if (effect is not null)
            {
                Effects[id] = effect;
            }
        }

        public double EffectSecondsLeft(string id) => Effects.TryGetValue(id, out EffectDescription? effect) ? effect.Seconds : 0;

        public void Detour(Vector3 position, double seconds) => DetourTo = position;

        public void Wear(string part, WornDescription? thing)
        {
            Worn.Remove(part);
            if (thing is not null)
            {
                Worn[part] = thing;
            }
        }

        public void CoverScreen(string color, double seconds) => Covered = seconds > 0;

        public void Message(string text) => Texts.Add(text);

        public void Notice(string text) => Texts.Add(text);

        public void Hud(string key, string text)
        {
            HudLines[key] = text;
            Texts.Add(text);
        }

        public int OpenMenu { get; private set; }

        public void ShowMenu(int number, string title, IReadOnlyList<string> items)
        {
            OpenMenu = number;
            Texts.Add(title);
            Texts.AddRange(items);
        }

        public List<string> Sounds { get; } = [];

        public void PlaySound(string file, float volume) => Sounds.Add(file);
    }
}
