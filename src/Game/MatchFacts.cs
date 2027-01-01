using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <param name="Changed">Whether the host has changed it. Such lines stand out.</param>
public sealed record MatchFact(string Name, string Value, bool Changed);

/// <summary>What the host has set, in words, for those who are about to join. Only what matters in this mode on this map.</summary>
public static class MatchFacts
{
    /// <summary>Worth a line even if nobody has touched them, in this order.</summary>
    private static readonly string[] m_Always = ["power_ups", "traps", "friendly_fire", "balance_teams", "grenades"];

    /// <summary>These mean nothing while the other rule is off.</summary>
    private static readonly Dictionary<string, string> m_Needs = new()
    {
        ["power_up_time"] = "power_ups", ["funny_hits_damage"] = "funny_hits", ["funny_hits_time"] = "funny_hits", ["watcher_time"] = "watcher", ["watcher_effect_time"] = "watcher", ["water_speed"] = "water", ["air_time"] = "water", ["kill_cam_time"] = "kill_cam",
    };

    /// <summary>The rule without which this one means nothing, or null.</summary>
    public static string? NeededBy(string id) => m_Needs.GetValueOrDefault(id);

    /// <summary>Said in another way, see <see cref="Of"/>.</summary>
    private static readonly string[] m_Special = ["time_of_day", "weather", "water"];

    /// <param name="mode">Null if it belongs to a mod that is not here yet. Then only the changes are known.</param>
    public static IReadOnlyList<MatchFact> Of(MatchInfo info, GameModeInfo? mode, GameMap? map, Func<string, string> nameOfMap)
    {
        Dictionary<string, double> changed = info.Changed.GroupBy(entry => entry.Id).ToDictionary(group => group.Key, group => group.First().Value);
        IReadOnlyList<SettingInfo> common = mode?.CommonSettings ?? CommonRules.All;
        var facts = new List<MatchFact>();
        if (mode?.Bots != false)
        {
            string skill = Loca.Text(Main.KeyOfSkill(info.BotSkill));
            facts.Add(new(Loca.Text("bots.title_short"), info.Bots == 0 ? Loca.Text("match.none") : Loca.Text(info.BotsFillUp ? "match.bots_fill" : "match.bots", info.Bots, skill), false));
        }

        if (mode is { Settings.Count: 0, BestMap: null })
        {
            facts.Add(new(Loca.Text("match.kills"), Limit(info.KillLimit), false));
            facts.Add(new(Loca.Text("match.time"), Limit(info.TimeLimitSeconds / 60.0), false));
        }

        // First what decides the match, then the usual questions, and at last everything else that is different here.
        facts.AddRange(mode?.MainSettings.Select(rule => FactOf(rule, changed)) ?? []);
        if (mode is not null)
        {
            facts.AddRange(m_Always.Where(Matters).Select(id => FactOf(common.First(rule => rule.Id == id), changed)));
        }

        if (map?.Light.HasDaylight != false)
        {
            facts.Add(new(Loca.Text("rules.time_of_day"), Loca.Text(info.Night ? "rules.time_night" : "rules.time_day"), changed.ContainsKey("time_of_day")));
        }

        if (info.Weather != Weather.Dry || (changed.ContainsKey("weather") && map?.Light.HasWeather != false))
        {
            facts.Add(new(Loca.Text("rules.weather"), Loca.Text(info.Weather switch { Weather.Rain => "rules.weather_rain", Weather.Storm => "rules.weather_storm", _ => "rules.weather_dry" }), changed.ContainsKey("weather")));
        }

        if (map?.Water is not null)
        {
            facts.Add(FactOf(common.First(rule => rule.Id == "water"), changed));
        }

        if (info.MapCount > 1)
        {
            facts.Add(new(Loca.Text(info.RandomMaps ? "match.maps_random" : "match.maps"), MapNames(info, nameOfMap), true));
        }

        if (info.BannedWeapons > 0)
        {
            facts.Add(new(Loca.Text("match.banned"), $"{info.BannedWeapons}", true));
        }

        IEnumerable<SettingInfo> others = common.Where(rule => mode is null || !m_Always.Contains(rule.Id)).Concat(mode?.Settings.Except(mode.MainSettings) ?? []);
        facts.AddRange(others.Where(rule => changed.ContainsKey(rule.Id) && !m_Special.Contains(rule.Id) && Matters(rule.Id)).Select(rule => FactOf(rule, changed)));
        return facts;

        double ValueOf(string id) => changed.TryGetValue(id, out double value) ? value : common.FirstOrDefault(rule => rule.Id == id)?.Default ?? 0;

        bool Matters(string id) => (id != "friendly_fire" || mode?.HasTeams != false) && (id != "balance_teams" || mode?.ChoosesTeams != false)
            && (id != "grenades" || mode is null || (mode.StartsWithGrenades && ValueOf("shop") < 0.5) || (mode.HasGrenades && ValueOf("grenades") == 0))
            && (id is not ("respawn_time" or "watcher_time") || mode?.Respawn != false)
            && (map is null ? id is not ("water_speed" or "air_time") : CommonRules.MattersOn(id, map))
            && (!m_Needs.TryGetValue(id, out string? other) || ValueOf(other) > 0);
    }

    /// <summary>The most important ones. The last line says how many are missing.</summary>
    public static IReadOnlyList<MatchFact> Shorten(IReadOnlyList<MatchFact> facts, int most) =>
        facts.Count <= most ? facts : [.. facts.Take(most - 1), new(Loca.Text("match.more", facts.Count - most + 1), "", true)];

    private static MatchFact FactOf(SettingInfo rule, Dictionary<string, double> changed)
    {
        bool isChanged = changed.TryGetValue(rule.Id, out double value);
        // From the network, so it can be anything.
        value = isChanged ? Math.Clamp(value, rule.Min, rule.Max) : rule.Default;
        string text = rule.Choices.Count > 0 ? Loca.Text(rule.Choices[Math.Clamp((int)value, 0, rule.Choices.Count - 1)])
            : rule is { Min: 0, Max: 1 } ? Loca.Text(value >= 0.5 ? "common.on" : "common.off")
            : value == 0 && (rule.Id is "power_ups" or "traps") ? Loca.Text("common.off")
            : value == 0 && rule.Id.EndsWith("_minutes", StringComparison.Ordinal) ? Loca.Text("host.unlimited") : Number(value);
        return new(Loca.Text(rule.NameKey), text, isChanged);
    }

    private static string MapNames(MatchInfo info, Func<string, string> nameOfMap)
    {
        const int most = 2;
        int left = info.MapCount - Math.Min(most, info.Maps.Count);
        string names = string.Join(", ", info.Maps.Take(most).Select(nameOfMap));
        return left == 0 ? names : names.Length == 0 ? $"{left}" : $"{names} +{left}";
    }

    private static string Limit(double value) => value == 0 ? Loca.Text("host.unlimited") : Number(value);

    private static string Number(double value) => value.ToString("0.##", Loca.Numbers);
}
