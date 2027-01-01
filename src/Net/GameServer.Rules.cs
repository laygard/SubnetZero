using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>Changing rules and maps while the server is running.</summary>
public sealed partial class GameServer
{
    private const int NormalGravity = 3;

    private static readonly (float Factor, string Text)[] m_Gravities = [(0.12f, "gravity.space"), (0.25f, "gravity.moon"), (0.5f, "gravity.mars"), (1, "gravity.earth"), (1.7f, "gravity.heavy")];

    private int m_Gravity = -1;
    private uint m_NextGravityTick;

    /// <summary>Speed of a landing that does no harm, about four and a half meters.</summary>
    private const float SafeFallSpeed = 11.5f;
    private const float DamagePerSpeed = 11;

    /// <summary>At night bots see less far than by day, like people.</summary>
    private const float NightSight = 0.65f;

    /// <summary>In pitch darkness in addition. About as far as the own torch reaches.</summary>
    private const float DarkSight = 0.45f;

    /// <summary>The same for the haze of the rain.</summary>
    private const float RainSight = 0.85f;

    /// <summary>For the rule that lets chance decide, thrown again for each match.</summary>
    private bool m_RandomNight;
    private bool m_ToldNight;
    private bool m_ToldDark;
    private Weather m_RandomWeather;
    private Weather m_ToldWeather;

    private GameSettings? m_NewSettings;
    private string? m_NextMap;
    private readonly List<Session> m_Kicked = [];
    private HashSet<byte> m_Banned = [];

    IReadOnlyList<(string Id, string NameKey)> IScriptWorld.Maps => Content.Maps.Values.Select(map => (map.Id, map.NameKey)).ToList();

    /// <summary>New rules from the host. Can be called from any thread, they count from the next round on.</summary>
    public void ChangeSettings(GameSettings settings) => Interlocked.Exchange(ref m_NewSettings, settings);

    /// <summary>Always happens between two matches and, if the mode asks for it, between two rounds.</summary>
    public void ApplySettings()
    {
        if (Interlocked.Exchange(ref m_NewSettings, null) is not GameSettings settings)
        {
            return;
        }

        settings = m_Mode.Complete(settings);
        // Mode, map, port and tick rate stay. Everything else may change.
        Settings = CommonRules.Apply(settings, settings.Rules).Sanitized() with
        {
            ModeId = Settings.ModeId,
            MapId = Settings.MapId,
            TickRate = Settings.TickRate,
            SnapshotEveryTicks = Settings.SnapshotEveryTicks,
            MaxRewindSeconds = Settings.MaxRewindSeconds,
        };
        ApplyRules();
        SendToAll(DescribeRules());
    }

    /// <summary>Called by modes between two rounds. The host can also apply rules in the middle of one, then nobody changes the team.</summary>
    void IScriptWorld.ApplySettings()
    {
        ApplySettings();
        BalanceBetweenRounds();
    }

    public bool SetNextMap(string id)
    {
        m_NextMap = Content.Maps.ContainsKey(id) ? id : m_NextMap;
        return m_NextMap == id;
    }

    public void Kick(IScriptPlayer player)
    {
        if (player is Session session)
        {
            m_Kicked.Add(session);
        }
    }

    /// <summary>At the end of a tick, because scripts can call it while the list of players is in use.</summary>
    private void RemoveKicked()
    {
        foreach (Session session in m_Kicked.Where(session => m_Sessions.ContainsValue(session)))
        {
            m_Writer.Begin(PacketType.Kicked);
            Send(m_Writer, session.EndPoint);
            Remove(session);
        }

        m_Kicked.Clear();
    }

    private void ApplyRules()
    {
        m_ScriptSettings.Clear();
        m_ScriptSettings["kill_limit"] = Settings.KillLimit;
        m_ScriptSettings["time_limit"] = Settings.TimeLimitSeconds;
        m_ScriptSettings["respawn_time"] = Settings.RespawnSeconds;
        m_ScriptSettings["max_health"] = Settings.MaxHealth;
        m_ScriptSettings["friendly_fire"] = Settings.FriendlyFire ? 1 : 0;
        m_ScriptSettings["grenades"] = Settings.Grenades;
        m_ScriptSettings["bot_skill"] = Settings.BotSkill;
        m_ScriptSettings["traps"] = Settings.Traps;
        m_ScriptSettings["power_ups"] = Settings.PowerUps;
        m_ScriptSettings["power_up_time"] = Settings.PowerUpSeconds;
        m_ScriptSettings["funny_hits"] = Settings.FunnyHits ? 1 : 0;
        m_ScriptSettings["funny_hits_damage"] = Settings.FunnyHitsDamage;
        m_ScriptSettings["funny_hits_time"] = Settings.FunnyHitsSeconds;
        m_ScriptSettings["animals"] = Settings.Animals ? 1 : 0;
        foreach (SettingInfo setting in m_Mode.Settings)
        {
            double value = Settings.Rules.GetValueOrDefault(setting.Id, setting.Default);
            m_ScriptSettings[setting.Id] = double.IsFinite(value) ? Math.Clamp(value, setting.Min, setting.Max) : setting.Default;
        }

        if (m_Mode.LetsHostChooseShop)
        {
            m_Mode = Content.Modes[m_Mode.Id].WithShop(m_ScriptSettings[GameModeInfo.ShopSetting] >= 0.5);
        }

        // Everybody always has something for close combat.
        byte always = m_Weapons.Fitting(byte.MaxValue, 3);
        m_Banned = m_Weapons.All.Where(weapon => m_Mode.Bans(weapon, Settings.BannedWeapons, Settings.AllowedWeapons) || (weapon.IsGrenade && Settings.Grenades == 0)).Select(weapon => m_Weapons.NumberOf(weapon.Id)).Where(number => number != always).ToHashSet();
    }

    /// <summary>The same for everybody. Clients only draw what the server says.</summary>
    public bool IsNight => Settings.TimeOfDay switch
    {
        _ when Settings.PitchDark => true,
        _ when !m_Map.Light.HasDaylight => m_Map.Light.IsNight,
        TimeOfDay.Day => false,
        TimeOfDay.Night => true,
        TimeOfDay.Random => m_RandomNight,
        _ => m_Map.Light.IsNight,
    };

    public Weather Weather => WeatherChoice.Of(Settings.Weather, m_Map.Light, m_RandomWeather);

    /// <summary>How far bots see.</summary>
    public float BotSight => Settings.PitchDark ? TorchSight * DarkSight : TorchSight;

    /// <summary>How far they see somebody with a torch, which makes no difference unless it is pitch dark.</summary>
    private float TorchSight => ViewMeters * (IsNight || AlarmAlways ? NightSight : 1) * (Weather != Weather.Dry ? RainSight : 1);

    /// <summary>In usual nights only some of them, or the light would be everywhere.</summary>
    private bool UsesTorch(Session bot) => Settings.PitchDark || (IsNight && bot.BotNumber % 2 == 0);

    private void ThrowSky() => (m_RandomNight, m_RandomWeather) = (m_Random.Next(2) == 0, WeatherChoice.Throw(m_Random.Next(100)));

    /// <summary>After everything that can change it.</summary>
    private void TellSky()
    {
        if (m_ToldNight != IsNight || m_ToldDark != Settings.PitchDark || m_ToldWeather != Weather)
        {
            SendToAll(DescribeRules());
        }
    }

    /// <summary>With the gravity of the moment and what clients have to know for reloading.</summary>
    private MovementSettings Movement
    {
        get
        {
            float tactical = Settings.TacticalReload ? Math.Max(Settings.EmptyReloadExtra, 0.001f) : 0;
            float time = Settings.ReloadTime / 100;
            MovementSettings usual = Settings.Movement;
            return m_Gravity < 0 && usual.TacticalReload == tactical && usual.ReloadTime == time ? usual
                : usual with { Gravity = usual.Gravity * (m_Gravity < 0 ? 1 : m_Gravities[m_Gravity].Factor), TacticalReload = tactical, ReloadTime = time };
        }
    }

    /// <summary>From time to time another gravity, if the host wants it.</summary>
    private void ChangeGravity()
    {
        if (Settings.GravityChangeSeconds <= 0 || m_Phase != MatchPhase.Running)
        {
            if (m_Gravity >= 0)
            {
                m_Gravity = -1;
                SendToAll(DescribeRules());
            }

            m_NextGravityTick = 0;
            return;
        }

        if (Tick < m_NextGravityTick)
        {
            return;
        }

        // Starts with the usual one, afterwards never the same twice.
        m_Gravity = m_NextGravityTick == 0 ? NormalGravity : (m_Gravity + m_Random.Next(1, m_Gravities.Length)) % m_Gravities.Length;
        bool first = m_NextGravityTick == 0;
        m_NextGravityTick = Tick + (uint)MathF.Max(1, Settings.GravityChangeSeconds * Settings.TickRate);
        SendToAll(DescribeRules());
        if (!first)
        {
            Banner(m_Gravities[m_Gravity].Text, 2.5);
        }
    }

    private RulesMessage DescribeRules()
    {
        (m_ToldNight, m_ToldDark, m_ToldWeather) = (IsNight, Settings.PitchDark, Weather);
        return new(m_Map.Id, Settings.MaxHealth, Movement, m_Banned.ToList(), m_ToldNight, m_ToldWeather, m_Mode.Shop, (byte)StartGrenades, m_ToldDark) { Match = OwnMatchInfo };
    }

    private MatchInfo OwnMatchInfo => MatchInfo.Of(Settings, m_Mode, IsNight, Weather);

    /// <summary>How many grenades everybody has at the start of a life.</summary>
    private int StartGrenades => m_Mode.StartsWithGrenades ? Settings.Grenades : 0;

    /// <summary>The wanted weapon, or another one for the same slot if it is not allowed.</summary>
    private byte Allowed(byte wanted, int slot)
    {
        byte weapon = m_Weapons.Fitting(wanted, slot);
        return !m_Banned.Contains(weapon) ? weapon
            : (byte)Math.Max(0, Enumerable.Range(0, m_Weapons.All.Count).FirstOrDefault(i => m_Weapons[i].Slot == slot && m_Weapons[i].Shield is null && !m_Banned.Contains((byte)i), weapon));
    }

    /// <summary>If a whole kind of weapon is not allowed, its slot stays empty.</summary>
    private void RemoveBanned(Session session)
    {
        for (int slot = 1; slot <= WeaponHandling.LastSlot; slot++)
        {
            if (m_Banned.Contains(session.State.SlotAt(slot).Weapon))
            {
                WeaponHandling.Take(ref session.State, m_Weapons, slot);
            }
        }
    }

    private void ChooseNextMap()
    {
        string? next = m_NextMap;
        List<string> rotation = Settings.MapRotation.Where(Content.Maps.ContainsKey).ToList();
        if (next is null && rotation.Count > 0)
        {
            List<string> others = rotation.Where(id => id != m_Map.Id).ToList();
            next = !Settings.RandomMapOrder ? rotation[(rotation.IndexOf(m_Map.Id) + 1) % rotation.Count]
                : others.Count > 0 ? others[m_Random.Next(others.Count)] : null;
        }

        m_NextMap = null;
        if (next is not null && next != m_Map.Id)
        {
            ChangeMap(Content.Maps[next]);
        }
    }

    /// <summary>Modes without bots use it to spread objects over the map. That should not make the first round start with a jerk.</summary>
    private void PrepareGrid() => m_Grid = m_Mode.Bots ? null : new NavGrid(m_Map);

    private void ChangeMap(GameMap map)
    {
        m_Map = map;
        m_History.Clear();
        PrepareGrid();
        m_FairPlaces.Clear();
        m_TeamPlaces = null;
        m_Decor = new DecorField(map, Content.Decor);
        m_Breaches = new BreachField(map);
        ChangeThings(map);
        m_Panes = new PaneField(map);
        m_NextGrid = null;
        m_WholeGrid = null;
        m_Blasts.Clear();
        ResetWater();
        SetAlarm(false);
        foreach (Entity entity in m_Entities.Values.ToList())
        {
            entity.Remove();
        }

        foreach (Session session in m_Sessions.Values)
        {
            session.Alive = false;
            session.Zones.Clear();
        }

        SendToAll(DescribeRules());
        // The brains know their way only on the old map.
        foreach (Session bot in m_Sessions.Values.Where(session => session.IsBot))
        {
            m_Grid ??= new NavGrid(map);
            bot.Brain = new BotBrain(m_Grid, map, m_Weapons, BotSkill.For(Settings.BotSkill, bot.BotNumber), m_Random.Next(1, 10000)) { HeadsOnly = Settings.HeadshotOnly, SavesRounds = Settings.TacticalReload, BlastFactor = BlastFactor };
        }
    }
}
