using System;
using System.Collections.Generic;
using System.Linq;

namespace SubnetZero.Core;

/// <summary>A number the host can change. Menu, files and scripts all use this one definition.</summary>
public sealed record SettingInfo
{
    public required string Id { get; init; }
    public required string NameKey { get; init; }
    public required double Default { get; init; }
    public required double Min { get; init; }
    public required double Max { get; init; }

    /// <summary>Loca keys if each number is a choice with a name, beginning with 0. Empty for a normal number.</summary>
    public IReadOnlyList<string> Choices { get; init; } = [];

    /// <summary>One of the few that are asked for before a match. All others are one page further.</summary>
    public bool Main { get; init; }
}

/// <summary>Rules that exist in every mode. Each one is defined exactly once, menu and files are made from this list.</summary>
public static class CommonRules
{
    private static readonly GameSettings m_Default = new();

    private static readonly (SettingInfo Info, Func<GameSettings, double> Read, Func<GameSettings, double, GameSettings> Apply)[] m_Rules =
    [
        Rule("max_health", m_Default.MaxHealth, 1, 10000, settings => settings.MaxHealth, (settings, value) => settings with { MaxHealth = (int)value }),
        Rule("respawn_time", m_Default.RespawnSeconds, 0, 60, settings => settings.RespawnSeconds, (settings, value) => settings with { RespawnSeconds = (float)value }),
        Rule("spawn_protection", m_Default.SpawnProtectionSeconds, 0, 60, settings => settings.SpawnProtectionSeconds, (settings, value) => settings with { SpawnProtectionSeconds = (float)value }),
        Rule("friendly_fire", 0, 0, 1, settings => settings.FriendlyFire ? 1 : 0, (settings, value) => settings with { FriendlyFire = value >= 0.5 }),
        Rule("balance_teams", 1, 0, 1, settings => settings.BalanceTeams ? 1 : 0, (settings, value) => settings with { BalanceTeams = value >= 0.5 }),
        Rule("headshot_only", 0, 0, 1, settings => settings.HeadshotOnly ? 1 : 0, (settings, value) => settings with { HeadshotOnly = value >= 0.5 }),
        Rule("reload_time", m_Default.ReloadTime, 50, 200, settings => settings.ReloadTime, (settings, value) => settings with { ReloadTime = (float)value }),
        Rule("tactical_reload", 0, 0, 1, settings => settings.TacticalReload ? 1 : 0, (settings, value) => settings with { TacticalReload = value >= 0.5 }),
        Rule("endless_ammo", 0, 0, 1, settings => settings.EndlessAmmo ? 1 : 0, (settings, value) => settings with { EndlessAmmo = value >= 0.5 }),
        Rule("reloading", 0, 0, 2, settings => (int)settings.Reloading, (settings, value) => settings with { Reloading = (ReloadRule)(int)value }, "rules.reloading_usual", "rules.reloading_never", "rules.reloading_one_round"),
        Rule("grenades", m_Default.Grenades, 0, 8, settings => settings.Grenades, (settings, value) => settings with { Grenades = (int)value }),
        Rule("explosion_radius", m_Default.ExplosionRadius, 50, 200, settings => settings.ExplosionRadius, (settings, value) => settings with { ExplosionRadius = (float)value }),
        Rule("fall_damage", m_Default.FallDamage, 0, 10, settings => settings.FallDamage, (settings, value) => settings with { FallDamage = (float)value }),
        Rule("breakable_walls", 1, 0, 1, settings => settings.BreakableWalls ? 1 : 0, (settings, value) => settings with { BreakableWalls = value >= 0.5 }),
        Rule("traps", m_Default.Traps, 0, 40, settings => settings.Traps, (settings, value) => settings with { Traps = (int)value }),
        Rule("power_ups", m_Default.PowerUps, 0, 40, settings => settings.PowerUps, (settings, value) => settings with { PowerUps = (int)value }),
        Rule("power_up_time", m_Default.PowerUpSeconds, 3, 60, settings => settings.PowerUpSeconds, (settings, value) => settings with { PowerUpSeconds = (float)value }),
        Rule("funny_hits", 0, 0, 1, settings => settings.FunnyHits ? 1 : 0, (settings, value) => settings with { FunnyHits = value >= 0.5 }),
        Rule("funny_hits_damage", m_Default.FunnyHitsDamage, 1, 100, settings => settings.FunnyHitsDamage, (settings, value) => settings with { FunnyHitsDamage = (float)value }),
        Rule("funny_hits_time", m_Default.FunnyHitsSeconds, 1, 30, settings => settings.FunnyHitsSeconds, (settings, value) => settings with { FunnyHitsSeconds = (float)value }),
        Rule("watcher", 0, 0, 1, settings => settings.Watcher ? 1 : 0, (settings, value) => settings with { Watcher = value >= 0.5 }),
        Rule("watcher_effect_time", m_Default.WatcherEffectSeconds, 3, 30, settings => settings.WatcherEffectSeconds, (settings, value) => settings with { WatcherEffectSeconds = (float)value }),
        Rule("watcher_time", m_Default.WatcherSeconds, 10, 120, settings => settings.WatcherSeconds, (settings, value) => settings with { WatcherSeconds = (float)value }),
        Rule("animals", 1, 0, 1, settings => settings.Animals ? 1 : 0, (settings, value) => settings with { Animals = value >= 0.5 }),
        Rule("water", 1, 0, 1, settings => settings.Water ? 1 : 0, (settings, value) => settings with { Water = value >= 0.5 }),
        Rule("water_speed", m_Default.WaterSpeed, 25, 400, settings => settings.WaterSpeed, (settings, value) => settings with { WaterSpeed = (float)value }),
        Rule("air_time", m_Default.AirSeconds, 3, 60, settings => settings.AirSeconds, (settings, value) => settings with { AirSeconds = (float)value }),
        Rule("speed", 100, 20, 400, settings => Percent(settings.Movement.RunSpeed, m_Default.Movement.RunSpeed), (settings, value) => settings with { Movement = Faster(settings.Movement, (float)value / 100) }),
        Rule("gravity", 100, 10, 400, settings => Percent(settings.Movement.Gravity, m_Default.Movement.Gravity), (settings, value) => settings with { Movement = settings.Movement with { Gravity = m_Default.Movement.Gravity * (float)value / 100 } }),
        Rule("gravity_change", m_Default.GravityChangeSeconds, 0, 600, settings => settings.GravityChangeSeconds, (settings, value) => settings with { GravityChangeSeconds = (float)value }),
        Rule("time_of_day", m_Default.TimeOfDay, 0, TimeOfDay.Random, settings => settings.TimeOfDay, (settings, value) => settings with { TimeOfDay = (int)value }, "rules.time_map", "rules.time_day", "rules.time_night", "rules.time_random"),
        Rule("permanent_alarm", 0, 0, 1, settings => settings.PermanentAlarm ? 1 : 0, (settings, value) => settings with { PermanentAlarm = value >= 0.5 }),
        Rule("weather", m_Default.Weather, 0, WeatherChoice.Random, settings => settings.Weather, (settings, value) => settings with { Weather = (int)value }, "rules.weather_map", "rules.weather_dry", "rules.weather_rain", "rules.weather_storm", "rules.weather_random"),
        Rule("kill_cam", m_Default.KillCam, 0, 2, settings => settings.KillCam, (settings, value) => settings with { KillCam = (int)value }, "rules.kill_cam_off", "rules.kill_cam_mode", "rules.kill_cam_always"),
        Rule("kill_cam_time", m_Default.KillCamSeconds, 1, 8, settings => settings.KillCamSeconds, (settings, value) => settings with { KillCamSeconds = (float)value }),
        Rule("mod_speed", m_Default.ModMegabytesPerSecond, 0, 10000, settings => settings.ModMegabytesPerSecond, (settings, value) => settings with { ModMegabytesPerSecond = (float)value }),
        Rule("mod_wait", m_Default.ModWaitSeconds, 0, 600, settings => settings.ModWaitSeconds, (settings, value) => settings with { ModWaitSeconds = (float)value }),
        Rule("jump", 100, 0, 300, settings => Percent(settings.Movement.JumpSpeed, m_Default.Movement.JumpSpeed), (settings, value) => settings with { Movement = settings.Movement with { JumpSpeed = m_Default.Movement.JumpSpeed * (float)value / 100 } }),
    ];

    public static IReadOnlyList<SettingInfo> All { get; } = Array.ConvertAll(m_Rules, rule => rule.Info);

    /// <summary>Settings with all changed rules. Values outside of the limits are corrected.</summary>
    public static GameSettings Apply(GameSettings settings, IReadOnlyDictionary<string, double> changed)
    {
        foreach ((SettingInfo info, _, Func<GameSettings, double, GameSettings> apply) in m_Rules)
        {
            if (changed.TryGetValue(info.Id, out double value) && double.IsFinite(value))
            {
                settings = apply(settings, Math.Clamp(value, info.Min, info.Max));
            }
        }

        return settings;
    }

    /// <summary>Whether a rule can change anything on this map. Without water, for example, nothing can rise.</summary>
    public static bool MattersOn(string id, GameMap map) => id switch
    {
        "water" or "water_speed" or "air_time" => map.Water is not null,
        "permanent_alarm" => map.Light.RedAlert,
        "weather" => map.Light.HasWeather,
        "time_of_day" => map.Light.HasDaylight,
        // Where the script for the animals finds room for them.
        "animals" => map.Zones.Any(zone => zone.Name == "chickens"),
        "breakable_walls" => map.Breaches.Count > 0,
        _ => true,
    };

    /// <summary>What a rule is set to, wherever the value came from. 0 for a rule that does not exist.</summary>
    public static double ValueOf(GameSettings settings, string id) => Math.Round(Array.Find(m_Rules, rule => rule.Info.Id == id).Read?.Invoke(settings) ?? 0, 3);

    /// <summary>Whether the host has left this rule alone, under both of its names.</summary>
    public static bool IsStandard(GameSettings settings, string id) => !settings.Rules.ContainsKey(id)
        && m_Rules.Any(rule => rule.Info.Id == id && rule.Apply(settings, rule.Info.Default) == settings);

    private static double Percent(float value, float usual) => 100.0 * value / usual;

    private static MovementSettings Faster(MovementSettings movement, float factor) => movement with
    {
        RunSpeed = m_Default.Movement.RunSpeed * factor,
        WalkSpeed = m_Default.Movement.WalkSpeed * factor,
        CrouchSpeed = m_Default.Movement.CrouchSpeed * factor,
    };

    private static (SettingInfo, Func<GameSettings, double>, Func<GameSettings, double, GameSettings>) Rule(
        string id, double standard, double min, double max, Func<GameSettings, double> read, Func<GameSettings, double, GameSettings> apply, params string[] choices) =>
        (new SettingInfo { Id = id, NameKey = $"rules.{id}", Default = standard, Min = min, Max = max, Choices = choices }, read, apply);
}
