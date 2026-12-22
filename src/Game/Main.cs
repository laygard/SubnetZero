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

/// <summary>Entry point: menus, starting and ending games.</summary>
public sealed partial class Main : Node
{
    private const double NoServerHintSeconds = 4;
    private const string UserModsFolder = "user://mods";

    /// <summary>The digits are final. Classes without weapons are shown in grey until they are filled.</summary>
    private static readonly (string Key, WeaponClass Class)[] m_WeaponClasses =
    [
        ("weapons.pistols", WeaponClass.Pistol),
        ("weapons.shotguns", WeaponClass.Shotgun),
        ("weapons.smgs", WeaponClass.Smg),
        ("weapons.rifles", WeaponClass.Rifle),
        ("weapons.snipers", WeaponClass.Sniper),
        ("weapons.machine_guns", WeaponClass.MachineGun),
        ("weapons.special", WeaponClass.Melee),
    ];

    private readonly TextMenu m_Menu = new();
    private readonly ColorRect m_Background = new() { Color = new Color(0.09f, 0.11f, 0.13f) };
    private readonly List<ulong> m_ServerSlots = [];
    private readonly Dictionary<ulong, string> m_SlotNames = [];
    private UserSettings m_Settings = new();
    private LanDiscoveryScanner? m_Scanner;
    private GameSession? m_Session;
    private IPEndPoint? m_LastServer;
    private string m_HostPassword = "";
    private string m_Notice = "";
    private double m_SearchSeconds;
    private readonly List<string> m_Bought = [];
    private uint m_BoughtInLife;
    private string[] m_ModRoots = [];
    private ModContent? m_Content;
    private ModCache m_Cache = null!;

    public TextMenu Menu => m_Menu;
    public GameSession? Session => m_Session;
    public ModCache Cache => m_Cache;

    public override void _Ready()
    {
        m_Settings = UserSettings.Load();
        var layer = new CanvasLayer { Layer = 10 };
        AddChild(layer);
        layer.AddChild(m_Background);
        m_Background.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        m_Background.MouseFilter = Control.MouseFilterEnum.Ignore;
        layer.AddChild(m_Menu);

        AutoTest? test = AutoTest.FromCommandLine(this);
        if (test is null)
        {
            m_Settings.Apply();
        }
        else
        {
            m_Settings = test.CreateSettings();
            Loca.SetLanguage(m_Settings.Language);
            AddChild(test);
        }

        LoadInstalledMods();
    }

    public override void _ExitTree() => m_Scanner?.Dispose();

    public override void _Process(double delta)
    {
        if (m_Scanner is not null)
        {
            m_Scanner.Poll();
            m_SearchSeconds += delta;
        }

        if (m_Session is null)
        {
            return;
        }

        if (m_Session.Host?.Error is Exception error)
        {
            GD.PushError(error.ToString());
            EndSession(Loca.Text("leave.server_error", error.Message));
        }
        else if (m_Session.Client.Status == ClientStatus.Disconnected)
        {
            DisconnectReason reason = m_Session.Client.Reason;
            EndSession(Loca.Text(KeyOf(reason), m_Session.Client.ReasonDetails), askForPassword: reason == DisconnectReason.WrongPassword);
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (m_Session is null || m_Menu.IsOpen || @event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        Action? open = key.PhysicalKeycode switch
        {
            Key.Escape => ShowGameMenu,
            Key.B when m_Session.Client.Status == ClientStatus.Connected && (Mode.FreeWeapons || Mode.Shop) => ShowWeaponMenu,
            Key.F1 when m_Session.Client.Status == ClientStatus.Connected && Mode.Shop => BuyAgain,
            Key.F2 when m_Session.Client.Status == ClientStatus.Connected && Mode.Shop => BuyProtection,
            Key.M when m_Session.Client.Status == ClientStatus.Connected && m_Session.Client.Session.HasTeams => ShowTeamMenu,
            _ => null,
        };
        if (open is not null)
        {
            GetViewport().SetInputAsHandled();
            open();
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut && m_Session is not null && !m_Menu.IsOpen && m_Session.InputOverride is null)
        {
            ShowGameMenu();
        }
    }

    /// <summary>Finds the folders for mods and loads the switched on ones. Without the base game nothing works.</summary>
    private void LoadInstalledMods()
    {
        string user = ProjectSettings.GlobalizePath(UserModsFolder);
        Directory.CreateDirectory(user);
        string start = OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("res://") : Path.GetDirectoryName(OS.GetExecutablePath())!;
        string? shipped = ModContent.FindModsFolder(start);
        m_ModRoots = shipped is null ? [user] : [shipped, Path.Combine(shipped, "examples"), user];
        string? problem = TryLoadMods(m_Settings.Mods);
        if (problem is not null && m_Settings.Mods.Count > 0)
        {
            m_Settings.Mods.Clear();
            string? second = TryLoadMods([]);
            if (second is null)
            {
                m_Notice = Loca.Text("mods.all_off", problem);
                ShowModsMenu(keepNotice: true);
                return;
            }

            problem = second;
        }

        if (problem is null)
        {
            ShowMainMenu();
            return;
        }

        GD.PushError(problem);
        OpenMenu(new MenuPage(() => "SUBNETZERO", () => [], () => GetTree().Quit(), () => Loca.Text("main.quit"), () => Loca.Text("mods.base_missing", problem)));
    }

    /// <summary>Returns the problem, or null if everything is loaded. After a problem the old content stays active.</summary>
    private string? TryLoadMods(IReadOnlyList<string> mods)
    {
        try
        {
            m_Content = ModContent.LoadFolders(m_ModRoots, mods);
        }
        catch (ModException exception)
        {
            return exception.Message;
        }

        m_Cache = new ModCache(ProjectSettings.GlobalizePath("user://mod-cache"), m_Content);
        Loca.Mods = m_Content;
        m_Settings.HostMode = m_Content.Modes.ContainsKey(m_Settings.HostMode) ? m_Settings.HostMode : m_Content.Modes.Keys.First();
        m_Settings.HostMap = m_Content.Maps.ContainsKey(m_Settings.HostMap) ? m_Settings.HostMap : m_Content.Maps.Keys.First();
        return null;
    }

    public void ShowModsMenu(bool keepNotice = false)
    {
        m_Notice = keepNotice ? m_Notice : "";
        OpenMenu(new MenuPage(
            () => Loca.Text("mods.title"),
            () => ModContent.FindFolders(m_ModRoots).Where(folder => Path.GetFileName(folder) != ModContent.BaseId).Select(ModItem).ToList(),
            () =>
            {
                m_Settings.Save();
                ShowMainMenu();
            },
            null,
            ModsNote));
    }

    private MenuItem ModItem(string folder)
    {
        string id = Path.GetFileName(folder);
        bool active = m_Settings.Mods.Contains(id);
        string name;
        try
        {
            (ModManifest manifest, string title) = ModContent.Describe(folder, m_Settings.Language);
            name = $"{title} {manifest.Version}";
        }
        catch (ModException exception)
        {
            return new MenuItem($"{id}   ({Loca.Text("mods.broken")})", () => m_Notice = exception.Message);
        }

        return new MenuItem(Loca.Text(active ? "mods.on" : "mods.off", name), () =>
        {
            List<string> wanted = active ? m_Settings.Mods.Where(other => other != id).ToList() : [.. m_Settings.Mods, id];
            string? problem = TryLoadMods(wanted);
            m_Notice = problem is null ? "" : Loca.Text("mods.problem", problem);
            m_Settings.Mods = problem is null ? wanted : m_Settings.Mods;
        });
    }

    private string ModsNote()
    {
        if (m_Notice.Length > 0)
        {
            return m_Notice;
        }

        IReadOnlyList<string> conflicts = m_Content!.Conflicts;
        return conflicts.Count > 0
            ? Loca.Text("mods.conflicts", string.Join('\n', conflicts.Take(5)))
            : Loca.Text("mods.note", ProjectSettings.GlobalizePath(UserModsFolder));
    }

    public void ShowMainMenu()
    {
        StopSearch();
        Loca.Mods = m_Content;
        OpenMenu(new MenuPage(
            () => "SUBNETZERO",
            () =>
            [
                new MenuItem(Loca.Text("main.find"), ShowFindMenu),
                new MenuItem(Loca.Text("main.host"), ShowHostMenu),
                new MenuItem(Loca.Text("main.mods"), () => ShowModsMenu()),
                new MenuItem(Loca.Text("main.options"), ShowOptions),
            ],
            () => GetTree().Quit(),
            () => Loca.Text("main.quit"),
            () => Loca.Text("main.version", Protocol.GameVersion)));
    }

    public void ShowFindMenu()
    {
        StopSearch();
        m_Scanner = new LanDiscoveryScanner();
        m_SearchSeconds = 0;
        m_ServerSlots.Clear();
        m_SlotNames.Clear();
        m_Notice = "";
        OpenMenu(new MenuPage(() => Loca.Text("find.title"), BuildServerList, ShowMainMenu, null, FindNote));
    }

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
                new MenuItem(Loca.Text("host.mode", Loca.Text(m_Content!.Modes[m_Settings.HostMode].NameKey)), () =>
                    m_Settings.HostMode = Next(m_Content.Modes.Keys.ToList(), m_Settings.HostMode)),
                new MenuItem(Loca.Text("host.map", Loca.Text(m_Content!.Maps[m_Settings.HostMap].NameKey)), () =>
                    m_Settings.HostMap = Next(m_Content.Maps.Keys.ToList(), m_Settings.HostMap)),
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
                : m_Settings.HostMaxPlayers > GameSettings.RecommendedPlayersWithoutDedicatedServer ? Loca.Text("host.many_players") : ""));
    }

    /// <summary>Rules of the chosen mode. The mode itself says which ones exist and what is allowed.</summary>
    private void ShowRules() => OpenMenu(new MenuPage(
        () => Loca.Text("rules.title", Loca.Text(m_Content!.Modes[m_Settings.HostMode].NameKey)),
        () =>
        {
            GameModeInfo mode = m_Content!.Modes[m_Settings.HostMode];
            var items = new List<MenuItem>();
            if (mode.Settings.Count == 0)
            {
                items.Add(NumberItem("host.kills", m_Settings.HostKillLimit, 10000, value => m_Settings.HostKillLimit = value));
                items.Add(NumberItem("host.time", m_Settings.HostTimeMinutes, 1440, value => m_Settings.HostTimeMinutes = value));
            }

            if (mode.HasTeams)
            {
                items.Add(new MenuItem(Loca.Text("rules.friendly_fire", Loca.Text(m_Settings.HostFriendlyFire ? "common.on" : "common.off")), () =>
                    m_Settings.HostFriendlyFire = !m_Settings.HostFriendlyFire));
            }

            Dictionary<string, double> changed = ChangedRules();
            items.AddRange(mode.Settings.Select(setting => RuleItem(setting, changed)));
            items.Add(new MenuItem(Loca.Text("rules.reset"), changed.Count == 0 ? null : changed.Clear));
            return items;
        },
        ShowHostMenu));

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

    private Dictionary<string, double> ChangedRules()
    {
        if (!m_Settings.HostRules.TryGetValue(m_Settings.HostMode, out Dictionary<string, double>? rules))
        {
            m_Settings.HostRules[m_Settings.HostMode] = rules = [];
        }

        return rules;
    }

    public void StartHosting()
    {
        m_Settings.Save();
        try
        {
            ServerHost host = ServerHost.Start(new GameSettings
            {
                ServerName = m_Settings.HostName,
                MaxPlayers = m_Settings.HostMaxPlayers,
                Password = m_HostPassword,
                ModeId = m_Settings.HostMode,
                MapId = m_Settings.HostMap,
                KillLimit = m_Settings.HostKillLimit,
                TimeLimitSeconds = m_Settings.HostTimeMinutes * 60,
                FriendlyFire = m_Settings.HostFriendlyFire,
                ModeSettings = new Dictionary<string, double>(ChangedRules()),
            }, m_Content!, log: text => GD.Print(text));
            StartSession(new IPEndPoint(IPAddress.Loopback, host.Port), m_HostPassword, host);
        }
        catch (Exception exception) when (exception is SocketException or IOException or ModException)
        {
            m_Notice = Loca.Text("host.failed", exception.Message);
        }
    }

    private GameModeInfo Mode => m_Session!.Client.Content.Modes[m_Session.Client.Session.ModeId];

    /// <summary>Choosing weapons freely or buying them, with the same digits in both cases.</summary>
    public void ShowWeaponMenu() => OpenMenu(
        new MenuPage(
            () => Mode.Shop ? Loca.Text("shop.title", m_Session!.Client.Own.Money.ToString("N0")) : Loca.Text("weapons.title"),
            () =>
            {
                List<MenuItem> items = m_WeaponClasses.Select(entry => new MenuItem(
                    Loca.Text(entry.Key), HasMenuEntries(entry.Class) ? () => ShowWeaponClass(entry.Key, entry.Class) : null)).ToList();
                if (Mode.Shop)
                {
                    items.Add(new MenuItem(Loca.Text("shop.grenades"), HasMenuEntries(WeaponClass.Grenade) ? () => ShowWeaponClass("shop.grenades", WeaponClass.Grenade) : null));
                    items.Add(new MenuItem(Loca.Text("shop.equipment"), ShowEquipment));
                }

                return items;
            },
            CloseMenu,
            () => Loca.Text("common.close"),
            () => !Mode.Shop ? Loca.Text("weapons.note") : Loca.Text(m_Session!.Client.Own.ShopOpen ? "shop.note" : "shop.closed")),
        sideMenu: true);

    public void ShowWeaponClass(string titleKey, WeaponClass weaponClass)
    {
        WeaponCatalog weapons = m_Session!.Client.Weapons;
        OpenMenu(
            new MenuPage(
                () => Mode.Shop ? Loca.Text("shop.class_title", Loca.Text(titleKey).ToUpper(), m_Session!.Client.Own.Money.ToString("N0")) : Loca.Text(titleKey).ToUpper(),
                () =>
                {
                    int last = weapons.All.Where(weapon => weapon.Class == weaponClass).Max(weapon => weapon.MenuPosition);
                    return Enumerable.Range(1, last).Select(position => WeaponItem(
                        weapons.All.FirstOrDefault(weapon => weapon.Class == weaponClass && weapon.MenuPosition == position))).ToList();
                },
                ShowWeaponMenu),
            sideMenu: true);
    }

    private void ShowEquipment() => OpenMenu(
        new MenuPage(
            () => Loca.Text("shop.class_title", Loca.Text("shop.equipment").ToUpper(), m_Session!.Client.Own.Money.ToString("N0")),
            () => m_Session!.Client.Content.Items.Where(item => item.MenuPosition > 0).OrderBy(item => item.MenuPosition)
                .Select(item => PricedItem(item.Id, Loca.Text(item.NameKey), item.Price)).ToList(),
            ShowWeaponMenu),
        sideMenu: true);

    private bool HasMenuEntries(WeaponClass weaponClass) =>
        m_Session!.Client.Weapons.All.Any(weapon => weapon.Class == weaponClass && (!Mode.Shop || weapon.Price > 0));

    private MenuItem PricedItem(string id, string name, int price)
    {
        OwnStatus own = m_Session!.Client.Own;
        return new MenuItem(Loca.Text("shop.entry", name, price.ToString("N0")), own.ShopOpen && own.Money >= price ? () =>
        {
            Buy(id);
            CloseMenu();
        } : null);
    }

    private void Buy(string id)
    {
        GameClient client = m_Session!.Client;
        // Everything bought in the same life belongs together and can be repeated with one key.
        if (m_BoughtInLife != client.Life)
        {
            m_BoughtInLife = client.Life;
            m_Bought.Clear();
        }

        m_Bought.Add(id);
        client.Buy(id);
    }

    private void BuyAgain()
    {
        foreach (string id in m_Bought.ToList())
        {
            m_Session!.Client.Buy(id);
        }
    }

    private void BuyProtection()
    {
        ItemInfo? best = m_Session!.Client.Content.Items.Where(item => item.Armor > 0 && item.MenuPosition > 0 && item.Price <= m_Session.Client.Own.Money)
            .OrderByDescending(item => item.Price).FirstOrDefault();
        if (best is not null)
        {
            m_Session.Client.Buy(best.Id);
        }
    }

    public void ShowTeamMenu() => OpenMenu(
        new MenuPage(
            () => Loca.Text("team.title"),
            () => new[] { "team.auto", "team.blue", "team.red" }.Select((key, team) => new MenuItem(
                team != 0 && m_Session?.Client.Team == team ? Loca.Text("team.current", Loca.Text(key)) : Loca.Text(key),
                () =>
                {
                    m_Session!.Client.WantedTeam = (byte)team;
                    CloseMenu();
                })).ToList(),
            CloseMenu,
            () => Loca.Text("common.close"),
            () => Loca.Text("team.note")),
        sideMenu: true);

    public void Join(IPEndPoint server, string password) => StartSession(server, password, null);

    /// <summary>Every server keeps its number while the list is open, so nobody joins the wrong one.</summary>
    private IReadOnlyList<MenuItem> BuildServerList()
    {
        IReadOnlyList<FoundServer> found = m_Scanner?.Servers ?? [];
        foreach (FoundServer server in found.Where(server => !m_ServerSlots.Contains(server.Info.InstanceId)))
        {
            m_ServerSlots.Add(server.Info.InstanceId);
        }

        var items = new List<MenuItem> { new(Loca.Text("find.address"), AskForAddress) };
        foreach (ulong id in m_ServerSlots)
        {
            FoundServer? server = found.FirstOrDefault(candidate => candidate.Info.InstanceId == id);
            if (server is null)
            {
                items.Add(new MenuItem(Loca.Text("find.gone", m_SlotNames.GetValueOrDefault(id, "")), null));
                continue;
            }

            m_SlotNames[id] = server.Info.Name;
            items.Add(DescribeServer(server));
        }

        return items;
    }

    private MenuItem DescribeServer(FoundServer server)
    {
        if (!server.IsCompatible)
        {
            return new MenuItem($"{server.Info.Name}   {Loca.Text("find.version", server.Info.GameVersion)}", null);
        }

        string text = Loca.Text(
            "find.entry", server.Info.Name, NameOfMap(server.Info.MapId), server.Info.Players, server.Info.MaxPlayers, Math.Max(1, Math.Round(server.PingMilliseconds)));
        if (server.IsFull)
        {
            return new MenuItem($"{text}   {Loca.Text("find.full")}", null);
        }

        return server.Info.HasPassword
            ? new MenuItem($"{text}   {Loca.Text("find.password")}", () =>
            {
                m_Notice = Loca.Text("find.enter_password", server.Info.Name);
                m_Menu.Edit("", 32, password => Join(server.EndPoint, password.Trim()), secret: true);
            })
            : new MenuItem(text, () => Join(server.EndPoint, ""));
    }

    private string FindNote()
    {
        if (m_Notice.Length > 0)
        {
            return m_Notice;
        }

        bool found = m_ServerSlots.Count > 0;
        return found ? "" : Loca.Text(m_SearchSeconds > NoServerHintSeconds ? "find.hint_none" : "find.searching");
    }

    private void AskForAddress()
    {
        m_Notice = "";
        m_Menu.Edit("", 64, text =>
        {
            if (IPEndPoint.TryParse(text.Trim(), out IPEndPoint? address) && address.AddressFamily == AddressFamily.InterNetwork)
            {
                Join(address.Port == 0 ? new IPEndPoint(address.Address, Protocol.DefaultGamePort) : address, "");
            }
            else
            {
                m_Notice = Loca.Text("find.bad_address");
            }
        });
    }

    private void ShowOptions() => OpenMenu(new MenuPage(
        () => Loca.Text("options.title"),
        () =>
        [
            new MenuItem(Loca.Text("options.name", m_Settings.PlayerName), () => m_Menu.Edit(m_Settings.PlayerName, TextRules.MaxPlayerNameLength, text =>
            {
                string name = TextRules.Clean(text, TextRules.MaxPlayerNameLength);
                m_Settings.PlayerName = name.Length > 0 ? name : m_Settings.PlayerName;
            })),
            new MenuItem(Loca.Text("options.language", Loca.Text("language.name")), () =>
            {
                int next = (Array.IndexOf(Loca.Languages, m_Settings.Language) + 1) % Loca.Languages.Length;
                m_Settings.Language = Loca.Languages[next];
                Loca.SetLanguage(m_Settings.Language);
            }),
            new MenuItem(Loca.Text("options.sensitivity", m_Settings.MouseSensitivity.ToString("0.0#")), () =>
                m_Menu.Edit(m_Settings.MouseSensitivity.ToString("0.0#"), 5, text =>
                {
                    if (float.TryParse(text.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture, out float value) && float.IsFinite(value))
                    {
                        m_Settings.MouseSensitivity = Math.Clamp(value, 0.1f, 10f);
                    }
                })),
            new MenuItem(Loca.Text("options.quality", Loca.Text(m_Settings.Quality switch { 0 => "options.low", 1 => "options.medium", _ => "options.high" })), () =>
                m_Settings.Quality = (m_Settings.Quality + 1) % 3),
            new MenuItem(Loca.Text("options.mod_keys"), m_Session?.Client.Actions.Count > 0 ? ShowModKeys : null),
            new MenuItem(Loca.Text("options.fullscreen", Loca.Text(m_Settings.FullScreen ? "common.on" : "common.off")), () =>
            {
                m_Settings.FullScreen = !m_Settings.FullScreen;
                m_Settings.Apply();
            }),
        ],
        () =>
        {
            m_Settings.Save();
            m_Session?.ApplyQuality();
            if (m_Session is null)
            {
                ShowMainMenu();
            }
            else
            {
                ShowGameMenu();
            }
        }));

    private void ShowGameMenu() => OpenMenu(new MenuPage(
        () => Loca.Text("game.menu"),
        () =>
        [
            new MenuItem(Loca.Text("game.resume"), CloseMenu),
            new MenuItem(Loca.Text("main.options"), ShowOptions),
            new MenuItem(Loca.Text("game.look"), m_Session?.Client.Status == ClientStatus.Connected ? ShowLookMenu : null),
            new MenuItem(Loca.Text("game.leave"), () => EndSession("")),
        ],
        CloseMenu,
        () => Loca.Text("common.close")));

    private void ShowModKeys() => OpenMenu(new MenuPage(
        () => Loca.Text("options.mod_keys").ToUpper(),
        () => m_Session!.Client.Actions.Select(action => new MenuItem(
            Loca.Text("options.mod_key", Loca.Text(action.NameKey), GameSession.KeyOf(m_Settings, action)),
            () => m_Menu.AskKey(key => m_Settings.ActionKeys[action.Id] = key.ToString()))).ToList(),
        ShowOptions));

    /// <summary>Character and skins. Everything comes from the mods that are active on this server.</summary>
    public void ShowLookMenu() => OpenMenu(new MenuPage(
        () => Loca.Text("look.title"),
        () =>
        {
            ModContent content = m_Session!.Client.Content;
            var items = new List<MenuItem>();
            if (content.Characters.Count > 0)
            {
                CharacterInfo character = content.Characters.FirstOrDefault(entry => entry.Id == m_Settings.Character) ?? content.Characters[0];
                items.Add(new MenuItem(Loca.Text("look.character", Loca.Text(character.NameKey)), () =>
                {
                    m_Settings.Character = Next(content.Characters.Select(entry => entry.Id).ToList(), character.Id);
                    m_Session.UpdateLook();
                }));
            }

            foreach (IGrouping<string, SkinInfo> group in content.Skins.GroupBy(skin => skin.Target))
            {
                string target = content.Weapons.All.FirstOrDefault(weapon => weapon.Id == group.Key)?.NameKey
                    ?? content.Characters.First(character => character.Id == group.Key).NameKey;
                SkinInfo? chosen = group.FirstOrDefault(skin => skin.Id == m_Settings.Skins.GetValueOrDefault(group.Key));
                string name = chosen is null ? Loca.Text("look.standard") : Loca.Text(chosen.NameKey);
                items.Add(new MenuItem(Loca.Text("look.skin", Loca.Text(target), name), () =>
                {
                    m_Settings.Skins[group.Key] = Next(["", .. group.Select(skin => skin.Id)], chosen?.Id ?? "");
                    m_Session.UpdateLook();
                }));
            }

            return items;
        },
        () =>
        {
            m_Settings.Save();
            ShowGameMenu();
        }));

    /// <summary>A menu from the script of a mod. It looks and works like all others.</summary>
    private void ShowScriptMenu(MenuMessage menu)
    {
        if (m_Menu.IsOpen)
        {
            return;
        }

        OpenMenu(
            new MenuPage(
                () => Loca.Message(menu.Title),
                () => menu.Items.Select((text, index) => new MenuItem(Loca.Message(text), () =>
                {
                    CloseMenu();
                    m_Session!.Client.SelectMenuItem(menu.Number, index + 1);
                })).ToList(),
                CloseMenu,
                () => Loca.Text("common.close")),
            sideMenu: true);
    }

    private void StartSession(IPEndPoint server, string password, ServerHost? host)
    {
        StopSearch();
        m_LastServer = server;
        m_Session = new GameSession(new GameClient(server, m_Settings.PlayerName, password, m_Cache) { PlayerKey = m_Settings.PlayerKey }, host, m_Settings);
        m_Session.MenuRequested += ShowScriptMenu;
        AddChild(m_Session);
        m_Background.Visible = false;
        CloseMenu();
    }

    private void EndSession(string message, bool askForPassword = false)
    {
        m_Session?.QueueFree();
        m_Session = null;
        m_Background.Visible = true;
        if (message.Length == 0)
        {
            ShowMainMenu();
            return;
        }

        OpenMenu(new MenuPage(() => Loca.Text("leave.title"), () => askForPassword ? [EnterPasswordItem()] : [], ShowMainMenu, null, () => message));
    }

    /// <summary>Also covers servers joined by address, where the password is only asked for by the server itself.</summary>
    private MenuItem EnterPasswordItem() => new(Loca.Text("leave.enter_password"), () =>
        m_Menu.Edit("", 32, password => Join(m_LastServer!, password.Trim()), secret: true));

    private MenuItem WeaponItem(Weapon? weapon)
    {
        if (weapon is null || m_Session is null)
        {
            return new MenuItem("-", null);
        }

        GameClient client = m_Session.Client;
        byte number = client.Weapons.NumberOf(weapon.Id);
        string name = Loca.Text(weapon.NameKey);
        if (Mode.Shop)
        {
            return weapon.Price > 0 ? PricedItem(weapon.Id, name, weapon.Price) : new MenuItem(name, null);
        }

        bool chosen = client.State.Primary.Weapon == number || client.State.Secondary.Weapon == number;
        return new MenuItem(chosen ? Loca.Text("weapons.chosen", name) : name, () =>
        {
            m_Session.ChooseWeapon(number);
            m_Settings.Save();
            CloseMenu();
        });
    }

    private MenuItem NumberItem(string key, int value, int maximum, Action<int> set) => new(
        Loca.Text(key, value == 0 ? Loca.Text("host.unlimited") : value),
        () => m_Menu.Edit(value.ToString(), 5, text =>
        {
            if (int.TryParse(text, out int number))
            {
                set(Math.Clamp(number, 0, maximum));
            }
        }));

    private string NameOfMap(string id) => m_Content!.Maps.TryGetValue(id, out GameMap? map) ? Loca.Text(map.NameKey) : id;

    private static string Next(IReadOnlyList<string> values, string current)
    {
        int index = values.ToList().IndexOf(current);
        return values[(index + 1) % values.Count];
    }

    /// <param name="sideMenu">Keeps mouse and movement in the game, only the digits belong to the menu.</param>
    private void OpenMenu(MenuPage page, bool sideMenu = false)
    {
        Input.MouseMode = sideMenu ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
        if (m_Session is not null)
        {
            m_Session.HasControl = sideMenu;
            m_Session.MenuOpen = true;
        }

        m_Menu.Open(page);
    }

    private void CloseMenu()
    {
        m_Menu.Close();
        Input.MouseMode = Input.MouseModeEnum.Captured;
        if (m_Session is not null)
        {
            m_Session.HasControl = true;
            m_Session.MenuOpen = false;
        }
    }

    private void StopSearch()
    {
        m_Scanner?.Dispose();
        m_Scanner = null;
    }

    private static string KeyOf(DisconnectReason reason) => reason switch
    {
        DisconnectReason.NoAnswer => "leave.no_answer",
        DisconnectReason.ServerClosed => "leave.server_closed",
        DisconnectReason.WrongVersion => "leave.wrong_version",
        DisconnectReason.WrongPassword => "leave.wrong_password",
        DisconnectReason.ServerFull => "leave.server_full",
        DisconnectReason.InvalidName => "leave.invalid_name",
        DisconnectReason.BadMods => "leave.bad_mods",
        _ => "leave.connection_lost",
    };
}
