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

    /// <summary>Beginning of the names of modes that exist with and without teams.</summary>
    private const string TeamPrefix = "team_";

    public void ShowHostMenu()
    {
        m_Notice = "";
        OpenMenu(new MenuPage(
            () => Loca.Text("host.title"),
            () =>
            [
                new MenuItem(Loca.Text("host.start"), StartHosting),
                new MenuItem(Loca.Text("host.name", m_Settings.HostName), () => m_Menu.Edit(m_Settings.HostName, TextRules.MaxServerNameLength, text =>
                {
                    string name = TextRules.Clean(text, TextRules.MaxServerNameLength);
                    m_Settings.HostName = name.Length > 0 ? name : m_Settings.HostName;
                })),
                new MenuItem(Loca.Text("host.mode", Loca.Text(m_Content!.Modes[m_Settings.HostMode].NameKey)), ShowModes),
                new MenuItem(Loca.Text("host.map", Loca.Text(m_Content!.Maps[m_Settings.HostMap].NameKey)), ShowMaps),
                !m_Content!.Modes[m_Settings.HostMode].Bots ? new MenuItem(Loca.Text("host.bots_impossible"), null)
                    : new MenuItem(m_Settings.HostBots == 0 ? Loca.Text("host.no_bots")
                    : Loca.Text(m_Settings.HostBotsFillUp ? "host.bots_fill" : "host.bots", m_Settings.HostBots, SkillName()), ShowBots),
                new MenuItem(Loca.Text(ChangedRules().Count > 0 ? "host.rules_changed" : "host.rules", ChangedRules().Count), ShowRules),
                new MenuItem(Loca.Text("host.players", m_Settings.HostMaxPlayers), () => m_Menu.Edit(m_Settings.HostMaxPlayers.ToString(), 5, text =>
                {
                    if (int.TryParse(text, out int players))
                    {
                        m_Settings.HostMaxPlayers = Math.Clamp(players, 2, ushort.MaxValue);
                    }
                })),
                new MenuItem(
                    Loca.Text("host.password", m_HostPassword.Length > 0 ? m_HostPassword : Loca.Text("common.empty")),
                    () => m_Menu.Edit(m_HostPassword, 32, text => m_HostPassword = text.Trim())),
            ],
            ShowMainMenu,
            null,
            () => m_Notice.Length > 0 ? m_Notice
                : m_Settings.HostMaxPlayers > GameSettings.RecommendedPlayersWithoutDedicatedServer ? Loca.Text("host.many_players") : "",
            () => PreviewOf(m_Content!.Maps[m_Settings.HostMap], m_Content.Modes[m_Settings.HostMode])));
    }

    /// <summary>All modes with an explanation, so nobody has to know their names.</summary>
    public void ShowModes() => OpenMenu(new MenuPage(
        () => Loca.Text("modes.title"),
        () => m_Content!.Modes.Values.Select(mode => new MenuItem(
            mode.Id == m_Settings.HostMode ? Loca.Text("weapons.chosen", Loca.Text(mode.NameKey)) : Loca.Text(mode.NameKey),
            () =>
            {
                m_Settings.HostMode = mode.Id;
                ShowHostMenu();
            },
            PreviewOf(mode))).ToList(),
        ShowHostMenu,
        null,
        null,
        () => PreviewOf(m_Content!.Modes[m_Settings.HostMode])));

    /// <summary>All maps with a picture from above.</summary>
    public void ShowMaps() => OpenMenu(new MenuPage(
        () => Loca.Text("maps.title"),
        () => m_Content!.Maps.Values.Select(map => new MenuItem(
            map.Id == m_Settings.HostMap ? Loca.Text("weapons.chosen", Loca.Text(map.NameKey)) : Loca.Text(map.NameKey),
            () =>
            {
                m_Settings.HostMap = map.Id;
                ShowHostMenu();
            },
            PreviewOf(map))).ToList(),
        ShowHostMenu,
        null,
        null,
        () => PreviewOf(m_Content!.Maps[m_Settings.HostMap])));

    private static MenuPreview PreviewOf(GameModeInfo mode) => new(mode.Id, Loca.Text(mode.NameKey)) { Text = ModeText.Describe(mode) };

    private static MenuPreview PreviewOf(GameMap map)
    {
        MapPicture picture = MapPicture.Of(map);
        string text = Loca.Text("maps.facts", Math.Round(picture.Plan.Width / picture.Plan.PixelsPerMeter), Math.Round(picture.Plan.Height / picture.Plan.PixelsPerMeter), map.Spawns.Count);
        return new MenuPreview(map.Id, Loca.Text(map.NameKey))
        {
            Map = map,
            Text = picture.Sites.Count == 0 ? text : $"{text}\n{Loca.Text("maps.sites", string.Join(", ", picture.Sites.Select(site => site.Letter)))}",
        };
    }

    /// <summary>What a match will look like: the place and what is played there.</summary>
    private static MenuPreview PreviewOf(GameMap map, GameModeInfo mode) => new($"{map.Id} {mode.Id}", $"{Loca.Text(mode.NameKey)}: {Loca.Text(map.NameKey)}") { Map = map, Text = ModeText.Describe(mode) };

    /// <summary>The match ends and the same map starts again with the rules as they are in the menu now.</summary>
    private void RestartMap()
    {
        if (m_Session?.Host is not ServerHost host)
        {
            return;
        }

        m_Settings.Save();
        host.ChangeSettings(HostSettings());
        try
        {
            // By name: without it the next map of a rotation would follow.
            host.Ask(server => server.StartMap(server.MapId));
        }
        catch (ObjectDisposedException)
        {
            // The server has just stopped. The reason is shown in a moment.
        }

        CloseMenu();
    }

    private void ShowBots() => OpenMenu(new MenuPage(
        () => Loca.Text("bots.title"),
        () =>
        [
            new MenuItem(Loca.Text("bots.more"), m_Settings.HostBots >= 64 ? null : () => ChangeBots(1)),
            new MenuItem(Loca.Text("bots.fewer"), m_Settings.HostBots <= 0 ? null : () => ChangeBots(-1)),
            new MenuItem(Loca.Text("bots.count", m_Settings.HostBots), () => m_Menu.Edit(m_Settings.HostBots.ToString(), 3, text =>
            {
                if (int.TryParse(text, out int bots))
                {
                    m_Settings.HostBots = Math.Clamp(bots, 0, 64);
                }
            })),
            new MenuItem(Loca.Text("bots.fill", Loca.Text(m_Settings.HostBotsFillUp ? "common.on" : "common.off")), () => m_Settings.HostBotsFillUp = !m_Settings.HostBotsFillUp),
            new MenuItem(Loca.Text("bots.skill", SkillName()), () => m_Settings.HostBotSkill = (m_Settings.HostBotSkill + 1) % 4),
        ],
        CloseHostPage,
        null,
        () => Loca.Text("bots.note")));

    private string SkillName() => Loca.Text(m_Settings.HostBotSkill switch { 0 => "bots.easy", 1 => "bots.medium", 2 => "bots.hard", _ => "bots.mixed" });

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
            ShowHostMenu();
        }
    }

    /// <summary>All rules. Common ones and those of the mode come from the same kind of list.</summary>
    private void ShowRules() => OpenMenu(new MenuPage(
        () => Loca.Text("rules.title", Loca.Text(m_Content!.Modes[m_Settings.HostMode].NameKey)),
        () =>
        {
            GameModeInfo mode = m_Content!.Modes[m_Settings.HostMode];
            HostRules rules = ChangedRules();
            var items = new List<MenuItem>();
            if (m_Session?.Host is not null)
            {
                items.Add(new MenuItem(Loca.Text("rules.now"), ApplyNow));
                items.Add(new MenuItem(Loca.Text("rules.restart"), RestartMap));
            }

            items.AddRange(
            [
                TeamsItem(mode),
                FriendlyFireItem(mode, rules),
                new(Loca.Text("rules.presets"), ShowPresets),
                new(Loca.Text("rules.banned", m_Content!.Weapons.All.Count(IsBanned)), ShowBannedClasses),
                new(Loca.Text("rules.maps", m_Settings.HostMaps.Count == 0 ? Loca.Text("common.empty") : m_Settings.HostMaps.Count), ShowRotation),
            ]);
            if (mode.Settings.Count == 0)
            {
                items.Add(NumberItem("host.kills", m_Settings.HostKillLimit, 10000, value => m_Settings.HostKillLimit = value));
                items.Add(NumberItem("host.time", m_Settings.HostTimeMinutes, 1440, value => m_Settings.HostTimeMinutes = value));
            }

            items.AddRange(mode.Settings.Concat(CommonRules.All.Where(rule => rule.Id != FriendlyFire)).Select(setting => RuleItem(setting, rules.Values)));
            items.Add(new MenuItem(Loca.Text("rules.reset"), rules.Count == 0 ? null : () => m_Settings.HostRules.Remove(m_Settings.HostMode)));
            return items;
        },
        CloseHostPage,
        null,
        () => m_Session is null ? "" : Loca.Text("rules.next_round"),
        () => PreviewOf(m_Content!.Modes[m_Settings.HostMode])));

    /// <summary>Everybody for themselves or two teams. Modes that exist in both kinds can be switched here.</summary>
    private MenuItem TeamsItem(GameModeInfo mode)
    {
        string text = Loca.Text("rules.teams", Loca.Text(mode.HasTeams ? "about.teams" : "about.solo"));
        int name = mode.Id.IndexOf(':') + 1;
        string other = mode.Id[name..].StartsWith(TeamPrefix, StringComparison.Ordinal) ? mode.Id.Remove(name, TeamPrefix.Length) : mode.Id.Insert(name, TeamPrefix);
        // The mode of a running match cannot be changed any more.
        bool possible = m_Session is null && m_Content!.Modes.TryGetValue(other, out GameModeInfo? twin) && twin.HasTeams != mode.HasTeams;
        return new MenuItem(text, possible ? () => m_Settings.HostMode = other : null);
    }

    private static MenuItem FriendlyFireItem(GameModeInfo mode, HostRules rules)
    {
        if (!mode.HasTeams)
        {
            return new MenuItem(Loca.Text("rules.own_team", Loca.Text("rules.needs_teams")), null);
        }

        bool on = rules.Values.GetValueOrDefault(FriendlyFire) >= 0.5;
        return new MenuItem(Loca.Text("rules.own_team", Loca.Text(on ? "rules.hurts" : "rules.is_safe")), () =>
        {
            if (on)
            {
                rules.Values.Remove(FriendlyFire);
            }
            else
            {
                rules.Values[FriendlyFire] = 1;
            }
        });
    }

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
                })));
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
            return new MenuItem(Loca.Text("rules.banned_class", Loca.Text(key), banned, weapons.Count), weapons.Count == 0 ? null : () => ShowBannedWeapons(key, weapons));
        }).ToList(),
        ShowRules));

    private void ShowBannedWeapons(string titleKey, List<Weapon> weapons) => OpenMenu(new MenuPage(
        () => Loca.Text(titleKey).ToUpper(),
        () =>
        {
            bool allowsParty = m_Content!.Modes[m_Settings.HostMode].PartyWeapons;
            List<MenuItem> items = weapons.Select(weapon => new MenuItem(
                Loca.Text(IsBanned(weapon) ? "rules.weapon_banned" : "rules.weapon_allowed", Loca.Text(weapon.NameKey)),
                weapon.Party && !allowsParty ? null : () => SetBanned(weapon, !IsBanned(weapon)))).ToList();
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
    private static bool IsIn(Weapon weapon, WeaponClass weaponClass) => weapon.Class == weaponClass || (weaponClass == WeaponClass.Melee && weapon.Class == WeaponClass.Special);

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
                }, PreviewOf(map));
            }).ToList();
            items.Add(new MenuItem(Loca.Text("rotation.random", Loca.Text(m_Settings.HostRandomMaps ? "common.on" : "common.off")), () => m_Settings.HostRandomMaps = !m_Settings.HostRandomMaps));
            return items;
        },
        ShowRules,
        null,
        () => Loca.Text("rotation.note")));

    private MenuItem RuleItem(SettingInfo setting, Dictionary<string, double> changed)
    {
        double value = changed.GetValueOrDefault(setting.Id, setting.Default);
        string text = Loca.Text("rules.entry", Loca.Text(setting.NameKey), value.ToString("0.##"));
        return new MenuItem(changed.ContainsKey(setting.Id) ? Loca.Text("rules.changed", text, setting.Default.ToString("0.##")) : text, () =>
            m_Menu.Edit(value.ToString("0.##"), 8, input =>
            {
                if (!double.TryParse(input.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double number)
                    || !double.IsFinite(number))
                {
                    return;
                }

                number = Math.Clamp(number, setting.Min, setting.Max);
                if (number == setting.Default)
                {
                    changed.Remove(setting.Id);
                }
                else
                {
                    changed[setting.Id] = number;
                }
            }));
    }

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

    public void StartHosting()
    {
        m_Settings.Save();
        try
        {
            ServerHost host = ServerHost.Start(HostSettings(), m_Content!, log: text => GD.Print(text), trustedLibraries: m_Settings.TrustedLibraries.Keys);
            StartSession(new IPEndPoint(IPAddress.Loopback, host.Port), m_HostPassword, host);
        }
        catch (Exception exception) when (exception is SocketException or IOException or ModException)
        {
            m_Notice = Loca.Text("host.failed", exception.Message);
        }
    }

    private GameModeInfo Mode => m_Session!.Client.Content.Modes[m_Session.Client.Session.ModeId];

    private MenuItem NumberItem(string key, int value, int maximum, Action<int> set) => new(
        Loca.Text(key, value == 0 ? Loca.Text("host.unlimited") : value),
        () => m_Menu.Edit(value.ToString(), 5, text =>
        {
            if (int.TryParse(text, out int number))
            {
                set(Math.Clamp(number, 0, maximum));
            }
        }));
}
