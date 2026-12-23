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

    public FakeWorld(string modeId, Dictionary<string, double>? settings = null)
    {
        Content = TestMatch.BaseContent;
        GameModeInfo mode = Content.Modes[modeId];
        Teams = mode.Teams;
        Settings = mode.Settings.ToDictionary(setting => setting.Id, setting => settings?.GetValueOrDefault(setting.Id, setting.Default) ?? setting.Default);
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
    public IReadOnlyDictionary<string, double> Settings { get; }
    public WeaponCatalog Weapons => Content.Weapons;
    public HashSet<string> Banned { get; } = [];

    public FakePlayer Join(string name, byte team, bool returned = false)
    {
        var player = new FakePlayer(this, (ushort)(m_Players.Select(other => (int)other.Id).DefaultIfEmpty().Max() + 1), name) { Team = team };
        m_Players.Add(player);
        Raise("PlayerJoin", ("player", player), ("returned", returned));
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

    public ScriptHit Raycast(Vector3 origin, Vector3 direction, float range, IScriptPlayer? ignore) => new(origin + (direction * range), range, null);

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

    public void PlaySoundAt(string file, Vector3 position, float distance) => Content.Locate(file);

    public void DrawLine(Vector3 from, Vector3 to, string color, double seconds)
    {
    }

    public void Banner(string text, double seconds) => Banners.Add(text);

    public void SetGoal(int goal)
    {
    }

    public void ClearField()
    {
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
        public float Yaw => 0;
        public float Pitch => 0;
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

        public void GoTo(Vector3? position, float radius, bool use)
        {
        }

        public bool Buy(string id) => world.MayBuy(this, id);

        /// <summary>The weapon a script has given since the last fresh start, or null.</summary>
        public string? Given { get; private set; }

        public bool Give(string weaponId)
        {
            Given = weaponId;
            return true;
        }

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

        public void Hurt(int damage, IScriptPlayer? attacker)
        {
        }

        public void Respawn()
        {
            Alive = true;
            Frozen = false;
            FreshStarts++;
            Items.Clear();
            world.Raise("PlayerSpawn", ("player", this));
        }

        public void Message(string text)
        {
        }

        public void Notice(string text)
        {
        }

        public void Hud(string key, string text)
        {
        }

        public void ShowMenu(int number, string title, IReadOnlyList<string> items)
        {
        }

        public void PlaySound(string file, float volume)
        {
        }
    }
}
