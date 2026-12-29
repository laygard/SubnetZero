using System;
using System.Collections.Generic;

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
}

/// <summary>Rules that exist in every mode. Each one is defined exactly once, menu and files are made from this list.</summary>
public static class CommonRules
{
    private static readonly GameSettings m_Default = new();

    private static readonly (SettingInfo Info, Func<GameSettings, double, GameSettings> Apply)[] m_Rules =
    [
        Rule("max_health", m_Default.MaxHealth, 1, 10000, (settings, value) => settings with { MaxHealth = (int)value }),
        Rule("respawn_time", m_Default.RespawnSeconds, 0, 60, (settings, value) => settings with { RespawnSeconds = (float)value }),
        Rule("spawn_protection", m_Default.SpawnProtectionSeconds, 0, 60, (settings, value) => settings with { SpawnProtectionSeconds = (float)value }),
        Rule("friendly_fire", 0, 0, 1, (settings, value) => settings with { FriendlyFire = value >= 0.5 }),
        Rule("headshot_only", 0, 0, 1, (settings, value) => settings with { HeadshotOnly = value >= 0.5 }),
        Rule("fall_damage", m_Default.FallDamage, 0, 10, (settings, value) => settings with { FallDamage = (float)value }),
        Rule("traps", m_Default.Traps, 0, 40, (settings, value) => settings with { Traps = (int)value }),
        Rule("power_ups", m_Default.PowerUps, 0, 20, (settings, value) => settings with { PowerUps = (int)value }),
        Rule("animals", 1, 0, 1, (settings, value) => settings with { Animals = value >= 0.5 }),
        Rule("kill_cam", m_Default.KillCam, 0, 2, (settings, value) => settings with { KillCam = (int)value }, "rules.kill_cam_off", "rules.kill_cam_fair", "rules.kill_cam_always"),
        Rule("speed", 100, 20, 400, (settings, value) => settings with { Movement = Faster(settings.Movement, (float)value / 100) }),
        Rule("gravity", 100, 10, 400, (settings, value) => settings with { Movement = settings.Movement with { Gravity = m_Default.Movement.Gravity * (float)value / 100 } }),
        Rule("gravity_change", m_Default.GravityChangeSeconds, 0, 600, (settings, value) => settings with { GravityChangeSeconds = (float)value }),
        Rule("time_of_day", m_Default.TimeOfDay, 0, TimeOfDay.Random, (settings, value) => settings with { TimeOfDay = (int)value }, "rules.time_map", "rules.time_day", "rules.time_night", "rules.time_random"),
        Rule("mod_speed", m_Default.ModMegabytesPerSecond, 0, 10000, (settings, value) => settings with { ModMegabytesPerSecond = (float)value }),
        Rule("mod_wait", m_Default.ModWaitSeconds, 0, 600, (settings, value) => settings with { ModWaitSeconds = (float)value }),
        Rule("jump", 100, 0, 300, (settings, value) => settings with { Movement = settings.Movement with { JumpSpeed = m_Default.Movement.JumpSpeed * (float)value / 100 } }),
    ];

    public static IReadOnlyList<SettingInfo> All { get; } = Array.ConvertAll(m_Rules, rule => rule.Info);

    /// <summary>Settings with all changed rules. Values outside of the limits are corrected.</summary>
    public static GameSettings Apply(GameSettings settings, IReadOnlyDictionary<string, double> changed)
    {
        foreach ((SettingInfo info, Func<GameSettings, double, GameSettings> apply) in m_Rules)
        {
            if (changed.TryGetValue(info.Id, out double value) && double.IsFinite(value))
            {
                settings = apply(settings, Math.Clamp(value, info.Min, info.Max));
            }
        }

        return settings;
    }

    /// <summary>Other standards of a mode. They only count where the host has changed nothing.</summary>
    public static GameSettings Apply(GameSettings settings, IReadOnlyDictionary<string, double> changed, IReadOnlyDictionary<string, double> standards)
    {
        var open = new Dictionary<string, double>();
        foreach ((SettingInfo info, Func<GameSettings, double, GameSettings> apply) in m_Rules)
        {
            // Some rules can also be set as a value of their own, without the list of changed rules.
            if (standards.TryGetValue(info.Id, out double value) && !changed.ContainsKey(info.Id) && apply(settings, info.Default) == settings)
            {
                open[info.Id] = value;
            }
        }

        return Apply(Apply(settings, open), changed);
    }

    private static MovementSettings Faster(MovementSettings movement, float factor) => movement with
    {
        RunSpeed = m_Default.Movement.RunSpeed * factor,
        WalkSpeed = m_Default.Movement.WalkSpeed * factor,
        CrouchSpeed = m_Default.Movement.CrouchSpeed * factor,
    };

    private static (SettingInfo, Func<GameSettings, double, GameSettings>) Rule(
        string id, double standard, double min, double max, Func<GameSettings, double, GameSettings> apply, params string[] choices) =>
        (new SettingInfo { Id = id, NameKey = $"rules.{id}", Default = standard, Min = min, Max = max, Choices = choices }, apply);
}
