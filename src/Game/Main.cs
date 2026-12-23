using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Entry point: menus, starting and ending games.</summary>
public sealed partial class Main : Node
{
    private const double NoServerHintSeconds = 4;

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

    public TextMenu Menu => m_Menu;
    public GameSession? Session => m_Session;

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

        ShowMainMenu();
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
            EndSession(Loca.Text(KeyOf(reason)), askForPassword: reason == DisconnectReason.WrongPassword);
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
            Key.B when m_Session.Client.Status == ClientStatus.Connected => ShowWeaponMenu,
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

    public void ShowMainMenu()
    {
        StopSearch();
        OpenMenu(new MenuPage(
            () => "SUBNETZERO",
            () =>
            [
                new MenuItem(Loca.Text("main.find"), ShowFindMenu),
                new MenuItem(Loca.Text("main.host"), ShowHostMenu),
                new MenuItem(Loca.Text("main.mods"), null),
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
                new MenuItem(Loca.Text("host.mode", Loca.Text($"mode.{m_Settings.HostMode}")), () =>
                    m_Settings.HostMode = Next(GameModes.All, m_Settings.HostMode)),
                new MenuItem(Loca.Text("host.map", Loca.Text($"map.{m_Settings.HostMap}")), () =>
                    m_Settings.HostMap = Next(GameMap.BuiltInIds, m_Settings.HostMap)),
                NumberItem("host.kills", m_Settings.HostKillLimit, 10000, value => m_Settings.HostKillLimit = value),
                NumberItem("host.time", m_Settings.HostTimeMinutes, 1440, value => m_Settings.HostTimeMinutes = value),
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
            });
            StartSession(new IPEndPoint(IPAddress.Loopback, host.Port), m_HostPassword, host);
        }
        catch (Exception exception) when (exception is SocketException or IOException)
        {
            m_Notice = Loca.Text("host.failed", exception.Message);
        }
    }

    public void ShowWeaponMenu() => OpenMenu(
        new MenuPage(
            () => Loca.Text("weapons.title"),
            () => m_WeaponClasses.Select(entry => new MenuItem(
                Loca.Text(entry.Key),
                WeaponCatalog.BuiltIn.All.Any(weapon => weapon.Class == entry.Class) ? () => ShowWeaponClass(entry.Key, entry.Class) : null)).ToList(),
            CloseMenu,
            () => Loca.Text("common.close"),
            () => Loca.Text("weapons.note")),
        sideMenu: true);

    public void ShowWeaponClass(string titleKey, WeaponClass weaponClass)
    {
        WeaponCatalog weapons = WeaponCatalog.BuiltIn;
        OpenMenu(
            new MenuPage(
                () => Loca.Text(titleKey).ToUpper(),
                () =>
                {
                    int last = weapons.All.Where(weapon => weapon.Class == weaponClass).Max(weapon => weapon.MenuPosition);
                    return Enumerable.Range(1, last).Select(position => WeaponItem(
                        weapons.All.FirstOrDefault(weapon => weapon.Class == weaponClass && weapon.MenuPosition == position))).ToList();
                },
                ShowWeaponMenu),
            sideMenu: true);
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
            new MenuItem(Loca.Text("options.fullscreen", Loca.Text(m_Settings.FullScreen ? "common.on" : "common.off")), () =>
            {
                m_Settings.FullScreen = !m_Settings.FullScreen;
                m_Settings.Apply();
            }),
        ],
        () =>
        {
            m_Settings.Save();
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
            new MenuItem(Loca.Text("game.leave"), () => EndSession("")),
        ],
        CloseMenu,
        () => Loca.Text("common.close")));

    private void StartSession(IPEndPoint server, string password, ServerHost? host)
    {
        StopSearch();
        m_LastServer = server;
        m_Session = new GameSession(new GameClient(server, m_Settings.PlayerName, password), host, m_Settings);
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

    private static string NameOfMap(string id) => GameMap.BuiltInIds.Contains(id) ? Loca.Text($"map.{id}") : id;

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
        DisconnectReason.MapMismatch => "leave.map_mismatch",
        _ => "leave.connection_lost",
    };
}
