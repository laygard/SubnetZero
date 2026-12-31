using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>The way to an own match: mode and map in any order, then only the settings that belong to them.</summary>
public sealed partial class Main
{
    // Which question comes first. The answer to it decides what the second page offers.
    private bool m_MapFirst;
    private bool m_ModeChosen;
    private bool m_MapChosen;

    private GameModeInfo HostedMode => m_Content!.Modes[m_Settings.HostMode];
    private GameMap HostedMap => m_Content!.Maps[m_Settings.HostMap];

    /// <summary>Where to begin.</summary>
    public void ShowHostMenu()
    {
        m_Notice = "";
        (m_ModeChosen, m_MapChosen) = (false, false);
        OpenMenu(new MenuPage(
            () => Loca.Text("host.title"),
            () =>
            [
                StartCard("create.by_mode", () => BeginWith(map: false), new MenuPreview("by_mode", "") { Symbol = ModeSymbol.Unknown }),
                StartCard("create.by_map", () => BeginWith(map: true), PreviewOf(m_Content!.Maps.Values.FirstOrDefault(map => map != HostedMap && PhotoOf(map)?.Invoke() is not null) ?? HostedMap)),
                StartCard("create.again", () =>
                {
                    (m_MapFirst, m_ModeChosen, m_MapChosen) = (false, true, true);
                    ShowNextStep();
                }, PreviewOf(HostedMap, HostedMode), Loca.Text(HostedMode.NameKey), Loca.Text(HostedMap.NameKey)) with { Subtitle = Loca.Text("create.playing", Loca.Text(HostedMode.NameKey), Loca.Text(HostedMap.NameKey)) },
            ],
            ShowMainMenu) { Cards = true, StartsMarked = true });
    }

    private static MenuItem StartCard(string key, Action action, MenuPreview preview, params object[] names) =>
        new(Loca.Text(key), action, preview with { Title = Loca.Text(key), Text = Loca.Text($"{key}_help", names) });

    private void BeginWith(bool map)
    {
        m_MapFirst = map;
        ShowNextStep();
    }

    /// <summary>The first question without an answer, or the settings. An answer that does not fit any more is asked for again.</summary>
    private void ShowNextStep()
    {
        bool fits = HostedMode.IsPlayableOn(HostedMap);
        bool modeOpen = !m_ModeChosen || (m_MapFirst && m_MapChosen && !fits);
        bool mapOpen = !m_MapChosen || (!m_MapFirst && m_ModeChosen && !fits);
        if (m_MapFirst ? !mapOpen && modeOpen : modeOpen)
        {
            ShowModes();
        }
        else if (mapOpen)
        {
            ShowMaps();
        }
        else
        {
            ShowHostSettings();
        }
    }

    /// <summary>All modes with an explanation, so nobody has to know their names.</summary>
    public void ShowModes() => OpenStep("modes.title", isMap: false, () => ModeCards(m_MapFirst ? HostedMap : null, m_Settings.HostMode, mode =>
    {
        m_Settings.HostMode = mode.Id;
        m_ModeChosen = true;
        if (!m_MapFirst && !m_MapChosen && mode.BestMap is string best && m_Content!.Maps.ContainsKey(best))
        {
            m_Settings.HostMap = best;
        }

        ShowNextStep();
    }));

    /// <summary>All maps with a picture.</summary>
    public void ShowMaps() => OpenStep("maps.title", isMap: true, () => MapCards(m_MapFirst ? null : HostedMode, m_Settings.HostMap, map =>
    {
        m_Settings.HostMap = map.Id;
        m_MapChosen = true;
        ShowNextStep();
    }));

    private void OpenStep(string title, bool isMap, Func<IReadOnlyList<MenuItem>> build)
    {
        bool isFirst = isMap == m_MapFirst;
        OpenMenu(new MenuPage(
            () => Loca.Text(title),
            build,
            isFirst ? ShowHostMenu : isMap ? ShowModes : ShowMaps,
            () => isFirst ? Loca.Text("common.back") : Loca.Text("create.back", Loca.Text(isMap ? "create.step_mode" : "create.step_map")))
        {
            Cards = true, StartsMarked = true, Tabs = () => Steps(isMap ? "create.step_map" : "create.step_mode"),
        });
    }

    /// <summary>The three steps in the order of this time. What has been answered can be opened again.</summary>
    private IReadOnlyList<MenuTab> Steps(string open)
    {
        MenuTab Step(int number, string key, string? answer, bool enabled, Action show) =>
            new(answer is null ? Loca.Text(key) : $"{Loca.Text(key)}: {answer}", key == open, show) { Step = number, Done = answer is not null, Enabled = enabled };

        MenuTab mode = Step(m_MapFirst ? 2 : 1, "create.step_mode", m_ModeChosen ? Loca.Text(HostedMode.NameKey) : null, !m_MapFirst || m_MapChosen, ShowModes);
        MenuTab map = Step(m_MapFirst ? 1 : 2, "create.step_map", m_MapChosen ? Loca.Text(HostedMap.NameKey) : null, m_MapFirst || m_ModeChosen, ShowMaps);
        MenuTab settings = Step(3, "create.step_settings", null, m_ModeChosen && m_MapChosen && HostedMode.IsPlayableOn(HostedMap), ShowHostSettings);
        return m_MapFirst ? [map, mode, settings] : [mode, map, settings];
    }

    /// <summary>The start, and the few settings that matter for this mode on this map. Everything else is behind "Rules".</summary>
    public void ShowHostSettings()
    {
        // Also after a visit to the rules or a start that has failed.
        (m_ModeChosen, m_MapChosen) = (true, true);
        OpenMenu(new MenuPage(
            () => Loca.Text("create.settings_title"),
            BuildHostSettings,
            m_MapFirst ? ShowModes : ShowMaps,
            () => Loca.Text("create.back", Loca.Text(m_MapFirst ? "create.step_mode" : "create.step_map")),
            () => m_Notice.Length > 0 ? m_Notice
                : m_Settings.HostMaxPlayers > GameSettings.RecommendedPlayersWithoutDedicatedServer ? Loca.Text("host.many_players") : "",
            () => PreviewOf(HostedMap, HostedMode)) { StartsMarked = true, Tabs = () => Steps("create.step_settings") });
    }

    private IReadOnlyList<MenuItem> BuildHostSettings()
    {
        (GameModeInfo mode, GameMap map, HostRules rules) = (HostedMode, HostedMap, ChangedRules());
        (string modeName, string mapName) = (Loca.Text(mode.NameKey), Loca.Text(map.NameKey));
        var items = new List<MenuItem>
        {
            new(Loca.Text("host.start"), StartHosting)
            {
                Control = new MenuControl(ControlKind.Primary), Help = $"{Loca.Text("create.playing", modeName, mapName)}\n\n{ModeText.Describe(mode)}\n\n{HelpOf("host.start")}",
            },
            Heading(Loca.Text("create.group_rules", modeName)),
        };
        if (mode.Settings.Count == 0 && mode.BestMap is null)
        {
            items.Add(NumberItem("host.kills", m_Settings.HostKillLimit, 10000, 5, value => m_Settings.HostKillLimit = value));
            items.Add(NumberItem("host.time", m_Settings.HostTimeMinutes, 1440, 5, value => m_Settings.HostTimeMinutes = value));
        }

        items.AddRange(mode.MainSettings.Select(setting => RuleItem(setting, rules.Values)));
        if (mode.HasTeams)
        {
            items.Add(FriendlyFireItem(mode, rules));
            items.AddRange(BalanceItems(mode));
        }

        items.Add(new MenuItem(Loca.Text(rules.Count > 0 ? "host.rules_changed" : "host.rules", rules.Count), ShowRules) { Help = HelpOf("host.rules") });
        items.Add(Heading(Loca.Text("create.group_map", mapName)));
        items.AddRange(CommonRuleItems(id => id == "time_of_day" || (id == "water" && map.Water is not null) || (id == "permanent_alarm" && map.Light.RedAlert)));
        items.Add(Heading(Loca.Text("create.group_players")));
        if (mode.Bots)
        {
            items.Add(mode.BotSettings.Count > 0 ? BotSkillItem() : BotsItem());
        }

        items.AddRange([PlayersItem(), HostNameItem(), PasswordItem()]);
        return items;
    }

    private static MenuItem Heading(string text) => new(text, null) { Control = new MenuControl(ControlKind.Heading) };

    private MenuItem PlayersItem() => new(Loca.Text("host.players", m_Settings.HostMaxPlayers), () => m_Menu.Edit(m_Settings.HostMaxPlayers.ToString(), 5, text =>
    {
        if (int.TryParse(text, out int players))
        {
            m_Settings.HostMaxPlayers = Math.Clamp(players, 2, ushort.MaxValue);
        }
    }))
    {
        Control = new MenuControl(ControlKind.Number, $"{m_Settings.HostMaxPlayers}") { Turn = way => m_Settings.HostMaxPlayers = Math.Clamp(m_Settings.HostMaxPlayers + way, 2, ushort.MaxValue), Changed = m_Settings.HostMaxPlayers != 16 },
        Help = HelpOf("host.players"),
    };

    private MenuItem HostNameItem() => new(Loca.Text("host.name", m_Settings.HostName), () => m_Menu.Edit(m_Settings.HostName, TextRules.MaxServerNameLength, text =>
    {
        string name = TextRules.Clean(text, TextRules.MaxServerNameLength);
        m_Settings.HostName = name.Length > 0 ? name : m_Settings.HostName;
    })) { Control = new MenuControl(ControlKind.Link, m_Settings.HostName), Help = HelpOf("host.name") };

    private MenuItem PasswordItem()
    {
        string shown = m_HostPassword.Length > 0 ? m_HostPassword : Loca.Text("common.empty");
        return new MenuItem(Loca.Text("host.password", shown), () => m_Menu.Edit(m_HostPassword, 32, text => m_HostPassword = text.Trim())) { Control = new MenuControl(ControlKind.Link, shown), Help = HelpOf("host.password") };
    }

    /// <summary>One card for each mode. Those that do not work on the map are grey and come last.</summary>
    /// <param name="map">Null as long as any map is possible.</param>
    private List<MenuItem> ModeCards(GameMap? map, string chosen, Action<GameModeInfo> choose) => m_Content!.Modes.Values
        .OrderBy(mode => map is not null && !mode.IsPlayableOn(map)).ThenBy(mode => map is null || mode.BestMap != map.Id).Select(mode =>
        {
            bool fits = map is null || mode.IsPlayableOn(map);
            string kind = Loca.Text(ModeText.KindOf(mode));
            string reason = fits ? "" : Loca.Text("create.no_targets_mode");
            return new MenuItem(Marked(mode.NameKey, mode.Id == chosen), fits ? () => choose(mode) : null, PreviewOf(mode) with { Warning = reason })
            {
                Chosen = mode.Id == chosen, Subtitle = !fits ? reason : mode.Bots ? kind : $"{kind}, {Loca.Text("create.no_bots")}",
            };
        }).ToList();

    /// <summary>One card for each map. Those on which the mode does not work are grey and come last.</summary>
    /// <param name="mode">Null as long as any mode is possible.</param>
    private List<MenuItem> MapCards(GameModeInfo? mode, string chosen, Action<GameMap> choose) => m_Content!.Maps.Values
        .OrderBy(map => mode?.IsPlayableOn(map) == false).ThenBy(map => mode?.BestMap != map.Id).Select(map =>
        {
            bool fits = mode?.IsPlayableOn(map) != false;
            string reason = fits ? "" : Loca.Text("create.no_targets");
            return new MenuItem(Marked(map.NameKey, map.Id == chosen), fits ? () => choose(map) : null, PreviewOf(map) with { Warning = reason })
            {
                Chosen = map.Id == chosen, Subtitle = !fits ? reason : mode?.BestMap == map.Id ? Loca.Text("create.best_map") : "",
            };
        }).ToList();

    private static string Marked(string nameKey, bool chosen) => chosen ? Loca.Text("weapons.chosen", Loca.Text(nameKey)) : Loca.Text(nameKey);

    private static MenuPreview PreviewOf(GameModeInfo mode) => new(mode.Id, Loca.Text(mode.NameKey)) { Symbol = mode.Id, Text = ModeText.Describe(mode) };
}
