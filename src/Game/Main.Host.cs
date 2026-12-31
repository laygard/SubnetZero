using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Hosting: mode, map, bots and rules. The same pages are used before the start and by the host during the game.</summary>
public sealed partial class Main
{
    private const string FriendlyFire = "friendly_fire";
    private const string BalanceTeams = "balance_teams";

    /// <summary>Beginning of the names of modes that exist with and without teams.</summary>
    private const string TeamPrefix = "team_";

    private MenuItem BotsItem()
    {
        string text = m_Settings.HostBots == 0 ? Loca.Text("host.no_bots") : Loca.Text(m_Settings.HostBotsFillUp ? "host.bots_fill" : "host.bots", m_Settings.HostBots, SkillName());
        return new MenuItem(text, ShowBots) { Control = new MenuControl(ControlKind.Link, text[(text.IndexOf(": ", StringComparison.Ordinal) + 2)..]), Help = HelpOf("host.bots") };
    }

    /// <summary>The photo of a map lies next to its model.</summary>
    private Func<Texture2D?>? PhotoOf(GameMap map) => map.Model is not string model || m_MenuAssets is not ModAssets assets ? null
        : () => assets.Picture(model[..^Path.GetExtension(model).Length] + ".jpg");

    private MenuPreview PreviewOf(GameMap map)
    {
        MapPicture picture = MapPicture.Of(map);
        string text = Loca.Text("maps.facts", Math.Round(picture.Plan.Width / picture.Plan.PixelsPerMeter), Math.Round(picture.Plan.Height / picture.Plan.PixelsPerMeter), map.Spawns.Count);
        return new MenuPreview(map.Id, Loca.Text(map.NameKey))
        {
            Map = map,
            Picture = PhotoOf(map),
            Text = (ModeText.Describe(map) is { Length: > 0 } about ? $"{about}\n\n" : "") + (picture.Sites.Count == 0 ? text : $"{text}\n{Loca.Text("maps.sites", string.Join(", ", picture.Sites.Select(site => site.Letter)))}"),
        };
    }

    /// <summary>What a match will look like: the place and what is played there.</summary>
    private MenuPreview PreviewOf(GameMap map, GameModeInfo mode) => new($"{map.Id} {mode.Id}", $"{Loca.Text(mode.NameKey)}: {Loca.Text(map.NameKey)}") { Picture = PhotoOf(map), Map = PhotoOf(map)?.Invoke() is null ? map : null, Text = ModeText.Describe(mode) };

    /// <summary>The match ends and the same map starts again with the rules as they are in the menu now.</summary>
    private void RestartMap()
    {
        if (m_Session?.Host is not ServerHost host)
        {
            return;
        }

        m_Settings.Save();
        host.ChangeSettings(HostSettings());
        // By name: without it the next map of a rotation would follow.
        StartMap(server => server.StartMap(server.MapId));
        CloseMenu();
    }

    private MenuItem BotSkillItem() => ChoiceItem("bots.skill", m_Skills.Select(skill => Loca.Text(skill.Key)).ToList(), Array.FindIndex(m_Skills, skill => skill.Level == m_Settings.HostBotSkill), index => m_Settings.HostBotSkill = m_Skills[index].Level);

    private void ShowBots() => OpenMenu(new MenuPage(
        () => Loca.Text("bots.title"),
        // Where the mode decides how many there are, only their skill is left.
        () => HostedMode.BotSettings.Count > 0 ? [BotSkillItem()] :
        [
            new MenuItem(Loca.Text("bots.count", m_Settings.HostBots), () => m_Menu.Edit(m_Settings.HostBots.ToString(), 3, text =>
            {
                if (int.TryParse(text, out int bots))
                {
                    ChangeBots(bots - m_Settings.HostBots);
                }
            })) { Control = new MenuControl(ControlKind.Slider, $"{m_Settings.HostBots}") { Share = m_Settings.HostBots / 32f, Slide = share => ChangeBots((int)MathF.Round(share * 32) - m_Settings.HostBots), Turn = ChangeBots }, Help = HelpOf("bots.count") },
            ToggleItem("bots.fill", m_Settings.HostBotsFillUp, value => m_Settings.HostBotsFillUp = value),
            BotSkillItem(),
        ],
        CloseHostPage,
        null,
        () => HostedMode.BotSettings.Count > 0 ? Loca.Text("bots.note_mode") : Loca.Text("bots.note")));

    /// <summary>From weak to strong, and a mixture at the end.</summary>
    private static readonly (int Level, string Key)[] m_Skills = [(BotSkill.Beginner, "bots.beginner"), (0, "bots.easy"), (1, "bots.medium"), (2, "bots.hard"), (BotSkill.Hardcore, "bots.hardcore"), (BotSkill.Mixed, "bots.mixed")];

    private string SkillName() => Loca.Text(KeyOfSkill(m_Settings.HostBotSkill));

    public static string KeyOfSkill(int level) => m_Skills.First(skill => skill.Level == level).Key;

    /// <summary>Rules can be changed before the start and, by the host, during the game.</summary>
    private void CloseHostPage()
    {
        m_Settings.Save();
        if (m_Session?.Host is ServerHost host)
        {
            host.ChangeSettings(HostSettings());
            ShowManage();
        }
        else
        {
            ShowHostSettings();
        }
    }

    /// <summary>What belongs to the player, and what is only for fun. All other common rules are technical.</summary>
    private static readonly string[] m_PlayerRules = ["max_health", "headshot_only", "reload_time", "tactical_reload", "respawn_time", "grenades", "explosion_radius", "kill_cam", "kill_cam_time", "spawn_protection", "fall_damage", "air_time", "speed", "jump"];

    private static readonly string[] m_FunRules = ["time_of_day", "permanent_alarm", "breakable_walls", "gravity", "gravity_change", "traps", "power_ups", "power_up_time", "funny_hits", "funny_hits_damage", "funny_hits_time", "water", "water_speed", "animals"];

    /// <summary>The rules of the mode itself, and complete sets of rules.</summary>
    private void ShowRules() => OpenRules("rules.tab_mode", () =>
    {
        GameModeInfo mode = m_Content!.Modes[m_Settings.HostMode];
        HostRules rules = ChangedRules();
        var items = new List<MenuItem>();
        if (m_Session?.Host is not null)
        {
            items.Add(new MenuItem(Loca.Text("rules.now"), ApplyNow) { Control = new MenuControl(ControlKind.Primary), Help = HelpOf("rules.now") });
            items.Add(new MenuItem(Loca.Text("rules.restart"), RestartMap) { Help = HelpOf("rules.restart") });
        }

        items.AddRange([new MenuItem(Loca.Text("rules.presets"), ShowPresets) { Help = HelpOf("rules.presets") }, TeamsItem(mode), FriendlyFireItem(mode, rules)]);
        items.AddRange(BalanceItems(mode));
        if (mode.Settings.Count == 0)
        {
            items.Add(NumberItem("host.kills", m_Settings.HostKillLimit, 10000, 5, value => m_Settings.HostKillLimit = value));
            items.Add(NumberItem("host.time", m_Settings.HostTimeMinutes, 1440, 5, value => m_Settings.HostTimeMinutes = value));
        }

        items.AddRange(mode.Settings.Select(setting => RuleItem(setting, rules.Values)));
        items.Add(new MenuItem(Loca.Text("rules.reset"), rules.Count == 0 ? null : () => m_Settings.HostRules.Remove(m_Settings.HostMode)) { Help = HelpOf("rules.reset") });
        return items;
    });

    private void ShowPlayerRules() => OpenRules("rules.tab_players", () => CommonRuleItems(m_PlayerRules.Contains));

    public void ShowFunRules() => OpenRules("rules.tab_fun", () => CommonRuleItems(m_FunRules.Contains));

    private void ShowMoreRules() => OpenRules("rules.tab_more", () =>
    [
        new MenuItem(Loca.Text("rules.banned", m_Content!.Weapons.All.Count(weapon => !weapon.Reserved && IsBanned(weapon))), ShowBannedClasses) { Control = new MenuControl(ControlKind.Link, $"{m_Content.Weapons.All.Count(weapon => !weapon.Reserved && IsBanned(weapon))}"), Help = HelpOf("rules.banned") },
        TextItem("rules.maps", m_Settings.HostMaps.Count == 0 ? Loca.Text("common.empty") : $"{m_Settings.HostMaps.Count}", ShowRotation),
        .. CommonRuleItems(id => !m_PlayerRules.Contains(id) && !m_FunRules.Contains(id)),
    ]);

    private List<MenuItem> CommonRuleItems(Func<string, bool> wanted) =>
        m_Content!.Modes[m_Settings.HostMode].CommonSettings.Where(rule => rule.Id is not (FriendlyFire or BalanceTeams) && (rule.Id != "grenades" || m_Content.Modes[m_Settings.HostMode].HasGrenades) && wanted(rule.Id)).Select(rule => RuleItem(rule, ChangedRules().Values)).ToList();

    private void OpenRules(string tab, Func<IReadOnlyList<MenuItem>> build)
    {
        (string Key, Action Open)[] tabs = [("rules.tab_mode", ShowRules), ("rules.tab_players", ShowPlayerRules), ("rules.tab_fun", ShowFunRules), ("rules.tab_more", ShowMoreRules)];
        OpenMenu(new MenuPage(
            () => Loca.Text("rules.title", Loca.Text(m_Content!.Modes[m_Settings.HostMode].NameKey)),
            build,
            CloseHostPage,
            null,
            () => m_Session is null ? "" : Loca.Text("rules.next_round"),
            () => PreviewOf(m_Content!.Modes[m_Settings.HostMode]))
        {
            Tabs = () => [.. tabs.Select(entry => new MenuTab(Loca.Text(entry.Key), entry.Key == tab, entry.Open))],
        });
    }

    /// <summary>Everybody for themselves or two teams. Modes that exist in both kinds can be switched here.</summary>
    private MenuItem TeamsItem(GameModeInfo mode)
    {
        string text = Loca.Text(ModeText.KindOf(mode));
        int name = mode.Id.IndexOf(':') + 1;
        string other = mode.Id[name..].StartsWith(TeamPrefix, StringComparison.Ordinal) ? mode.Id.Remove(name, TeamPrefix.Length) : mode.Id.Insert(name, TeamPrefix);
        // The mode of a running match cannot be changed any more.
        bool possible = m_Session is null && m_Content!.Modes.TryGetValue(other, out GameModeInfo? twin) && twin.HasTeams != mode.HasTeams;
        void Switch() => m_Settings.HostMode = other;
        return new MenuItem(Loca.Text("rules.teams", text), possible ? Switch : null)
        {
            Control = new MenuControl(ControlKind.Choice, text) { Index = mode.HasTeams ? 1 : 0, Count = 2, Turn = possible ? _ => Switch() : null },
            Help = HelpOf("rules.teams"),
        };
    }

    private static MenuItem FriendlyFireItem(GameModeInfo mode, HostRules rules)
    {
        if (!mode.HasTeams)
        {
            return new MenuItem(Loca.Text("rules.own_team", Loca.Text("rules.needs_teams")), null) { Control = new MenuControl(ControlKind.Link, Loca.Text("rules.needs_teams")), Help = HelpOf("rules.own_team") };
        }

        bool on = rules.Values.GetValueOrDefault(FriendlyFire) >= 0.5;
        return new MenuItem(Loca.Text("rules.own_team", OnOff(on)), () =>
        {
            if (on)
            {
                rules.Values.Remove(FriendlyFire);
            }
            else
            {
                rules.Values[FriendlyFire] = 1;
            }
        }) { Control = new MenuControl(ControlKind.Toggle, OnOff(on)) { On = on, Changed = on }, Help = HelpOf("rules.own_team") };
    }

    /// <summary>Nothing in modes without teams.</summary>
    private IEnumerable<MenuItem> BalanceItems(GameModeInfo mode) => mode.ChoosesTeams ? mode.CommonSettings.Where(rule => rule.Id == BalanceTeams).Select(rule => RuleItem(rule, ChangedRules().Values)) : [];

    private void ShowPresets() => OpenMenu(new MenuPage(
        () => Loca.Text("rules.presets").ToUpper(),
        () =>
        {
            var items = new List<MenuItem>
            {
                new(Loca.Text("presets.save"), () => m_Menu.Edit("", 24, name =>
                {
                    if (TextRules.Clean(name, 24) is { Length: > 0 } clean)
                    {
                        HostRules rules = ChangedRules();
                        m_Settings.SavePreset(new PresetInfo { NameKey = clean, Mode = m_Settings.HostMode, Rules = rules.Values, BannedWeapons = [.. rules.Banned], AllowedWeapons = [.. rules.Allowed] });
                    }
                })),
            };
            items.AddRange(m_Content!.Presets.Concat(m_Settings.LoadPresets()).Where(preset => preset.Mode is null || preset.Mode == m_Settings.HostMode)
                .Select(preset => new MenuItem(Loca.Text(preset.NameKey), () =>
                {
                    m_Settings.HostRules[m_Settings.HostMode] = new HostRules { Values = new Dictionary<string, double>(preset.Rules), Banned = [.. preset.BannedWeapons], Allowed = [.. preset.AllowedWeapons] };
                    ShowRules();
                }) { Help = HelpOf(preset.NameKey) }));
            return items;
        },
        ShowRules,
        null,
        () => Loca.Text("presets.note", UserSettings.PresetFolder)));

    private void ShowBannedClasses() => OpenMenu(new MenuPage(
        () => Loca.Text("rules.banned_title"),
        () => m_WeaponClasses.Append(("shop.grenades", WeaponClass.Grenade)).Select(entry =>
        {
            (string key, WeaponClass weaponClass) = entry;
            List<Weapon> weapons = m_Content!.Weapons.All.Where(weapon => IsIn(weapon, weaponClass) && weapon is not { Slot: 3, Default: true }).ToList();
            int banned = weapons.Count(IsBanned);
            return new MenuItem(Loca.Text("rules.banned_class", Loca.Text(key), banned, weapons.Count), weapons.Count == 0 ? null : () => ShowBannedWeapons(key, weapons)) { Control = new MenuControl(ControlKind.Link, $"{banned} / {weapons.Count}"), Help = HelpOf("rules.banned") };
        }).ToList(),
        ShowMoreRules));

    private void ShowBannedWeapons(string titleKey, List<Weapon> weapons) => OpenMenu(new MenuPage(
        () => Loca.Text(titleKey).ToUpper(),
        () =>
        {
            bool allowsParty = m_Content!.Modes[m_Settings.HostMode].PartyWeapons;
            List<MenuItem> items = weapons.Select(weapon => new MenuItem(
                Loca.Text(IsBanned(weapon) ? "rules.weapon_banned" : "rules.weapon_allowed", Loca.Text(weapon.NameKey)),
                weapon.Party && !allowsParty ? null : () => SetBanned(weapon, !IsBanned(weapon)), PreviewOf(weapon))
            {
                Control = new MenuControl(ControlKind.Toggle, Loca.Text(IsBanned(weapon) ? "rules.is_banned" : "rules.is_allowed")) { On = !IsBanned(weapon) },
            }).ToList();
            bool all = weapons.All(IsBanned);
            items.Add(new MenuItem(Loca.Text(all ? "rules.allow_all" : "rules.ban_all"), () => weapons.ForEach(weapon => SetBanned(weapon, !all))));
            return items;
        },
        ShowBannedClasses));

    private bool IsBanned(Weapon weapon) => m_Content!.Modes[m_Settings.HostMode].Bans(weapon, ChangedRules().Banned, ChangedRules().Allowed);

    private void SetBanned(Weapon weapon, bool banned)
    {
        HostRules rules = ChangedRules();
        bool byMode = m_Content!.Modes[m_Settings.HostMode].BannedWeapons.Contains(weapon.Id);
        rules.Banned.Remove(weapon.Id);
        rules.Allowed.Remove(weapon.Id);
        if (banned != byMode)
        {
            (banned ? rules.Banned : rules.Allowed).Add(weapon.Id);
        }
    }

    /// <summary>Close combat and special weapons share one digit of the menu.</summary>
    private static bool IsIn(Weapon weapon, WeaponClass weaponClass) =>
        // The menu for close combat is full, and a shield takes the place of a large weapon.
        !weapon.Reserved && (weapon.Shield is not null ? weaponClass == WeaponClass.MachineGun : weapon.Class == weaponClass || (weaponClass == WeaponClass.Melee && weapon.Class == WeaponClass.Special));

    /// <summary>Which weapons are used and how well they hit. Only for the host.</summary>
    private void ShowStatistics() => OpenMenu(new MenuPage(
        () => Loca.Text("statistics.title"),
        () => m_Session!.Host!.Statistics.OrderByDescending(entry => entry.Kills).ThenByDescending(entry => entry.Damage).Select(entry => new MenuItem(
            Loca.Text("statistics.entry", Loca.Text(m_Session.Client.Weapons.All.FirstOrDefault(weapon => weapon.Id == entry.Id)?.NameKey ?? entry.Id), entry.Kills, entry.Damage, entry.Shots, entry.Hits, entry.Headshots),
            () => { })).ToList(),
        ShowManage,
        null,
        () => Loca.Text("statistics.note")));

    /// <summary>Maps are played in the order in which they were chosen.</summary>
    private void ShowRotation() => OpenMenu(new MenuPage(
        () => Loca.Text("rotation.title"),
        () =>
        {
            List<MenuItem> items = m_Content!.Maps.Values.Select(map =>
            {
                int place = m_Settings.HostMaps.IndexOf(map.Id) + 1;
                string name = Loca.Text(map.NameKey);
                return new MenuItem(place == 0 ? Loca.Text("rotation.off", name) : Loca.Text("rotation.on", place, name), () =>
                {
                    if (!m_Settings.HostMaps.Remove(map.Id))
                    {
                        m_Settings.HostMaps.Add(map.Id);
                    }
                }, PreviewOf(map)) { Control = new MenuControl(ControlKind.Toggle, place == 0 ? "" : $"{place}.") { On = place > 0 } };
            }).ToList();
            items.Add(ToggleItem("rotation.random", m_Settings.HostRandomMaps, value => m_Settings.HostRandomMaps = value));
            return items;
        },
        ShowMoreRules,
        null,
        () => Loca.Text("rotation.note")));

    private MenuItem RuleItem(SettingInfo setting, Dictionary<string, double> changed)
    {
        double value = changed.GetValueOrDefault(setting.Id, setting.Default);
        bool isChanged = changed.ContainsKey(setting.Id);
        void Set(double number)
        {
            number = Math.Clamp(Math.Round(number, 2), setting.Min, setting.Max);
            if (number == setting.Default)
            {
                changed.Remove(setting.Id);
            }
            else
            {
                changed[setting.Id] = number;
            }
        }

        string help = HelpOf(setting.NameKey);
        if (setting.Choices.Count > 0)
        {
            IReadOnlyList<string> choices = setting.Choices;
            int now = Math.Clamp((int)value, 0, choices.Count - 1);
            string name = Loca.Text(choices[now]);
            void Turn(int way) => Set((now + way + choices.Count) % choices.Count);
            return new MenuItem(Loca.Text("rules.entry", Loca.Text(setting.NameKey), name), () => Turn(1))
            {
                Control = new MenuControl(ControlKind.Choice, name) { Index = now, Count = choices.Count, Turn = Turn, Changed = isChanged },
                Help = $"{help}\n\n{Loca.Text("rules.standard", Loca.Text(choices[(int)setting.Default]))}",
            };
        }

        string standard = Loca.Text("rules.standard", setting is { Min: 0, Max: 1 } ? OnOff(setting.Default >= 0.5) : setting.Default.ToString("0.##"));
        help = help.Length == 0 ? standard : $"{help}\n\n{standard}";
        if (setting is { Min: 0, Max: 1 })
        {
            bool on = value >= 0.5;
            return new MenuItem(Loca.Text("rules.entry", Loca.Text(setting.NameKey), OnOff(on)), () => Set(on ? 0 : 1)) { Control = new MenuControl(ControlKind.Toggle, OnOff(on)) { On = on, Changed = isChanged }, Help = help };
        }

        string text = Loca.Text("rules.entry", Loca.Text(setting.NameKey), value.ToString("0.##"));
        double step = StepOf(value, setting);
        return new MenuItem(isChanged ? Loca.Text("rules.changed", text, setting.Default.ToString("0.##")) : text, () =>
            m_Menu.Edit(value.ToString("0.##"), 8, input =>
            {
                if (double.TryParse(input.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double number) && double.IsFinite(number))
                {
                    Set(number);
                }
            }))
        {
            // Back from a round number it goes to the next smaller step, not below it.
            Control = new MenuControl(ControlKind.Number, value.ToString("0.##")) { Turn = way => Set(way > 0 ? (Math.Floor(value / step) + 1) * step : (Math.Ceiling(value / step) - 1) * step), Changed = isChanged },
            Help = help,
        };
    }

    /// <summary>Large numbers change in large steps.</summary>
    private static double StepOf(double value, SettingInfo setting) => setting.Max <= 40 && setting.Min < 1 && setting.Min > 0 ? 0.5
        : setting.Max <= 40 ? 1 : value >= 5000 ? 1000 : value >= 1000 ? 500 : value >= 200 ? 50 : value >= 60 ? 10 : value >= 15 || setting.Max >= 400 ? 5 : 1;

    private HostRules ChangedRules()
    {
        if (!m_Settings.HostRules.TryGetValue(m_Settings.HostMode, out HostRules? rules))
        {
            m_Settings.HostRules[m_Settings.HostMode] = rules = new HostRules();
        }

        return rules;
    }

    private GameSettings HostSettings()
    {
        HostRules rules = ChangedRules();
        return new GameSettings
        {
            ServerName = m_Settings.HostName,
            MaxPlayers = m_Settings.HostMaxPlayers,
            Password = m_HostPassword,
            ModeId = m_Settings.HostMode,
            MapId = m_Settings.HostMap,
            KillLimit = m_Settings.HostKillLimit,
            TimeLimitSeconds = m_Settings.HostTimeMinutes * 60,
            Bots = m_Settings.HostBots,
            BotsFillUp = m_Settings.HostBotsFillUp,
            BotSkill = m_Settings.HostBotSkill,
            Rules = new Dictionary<string, double>(rules.Values),
            BannedWeapons = [.. rules.Banned],
            AllowedWeapons = [.. rules.Allowed],
            MapRotation = [.. m_Settings.HostMaps],
            RandomMapOrder = m_Settings.HostRandomMaps,
        };
    }

    private GameModeInfo Mode => m_Session!.Client.Mode;

    private MenuItem NumberItem(string key, int value, int maximum, int step, Action<int> set)
    {
        string shown = value == 0 ? Loca.Text("host.unlimited") : $"{value}";
        return new MenuItem(Loca.Text(key, shown), () => m_Menu.Edit(value.ToString(), 5, text =>
        {
            if (int.TryParse(text, out int number))
            {
                set(Math.Clamp(number, 0, maximum));
            }
        })) { Control = new MenuControl(ControlKind.Number, shown) { Turn = way => set(Math.Clamp(value + (way * step), 0, maximum)) }, Help = HelpOf(key) };
    }
}
