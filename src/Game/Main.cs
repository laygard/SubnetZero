using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Entry point: menus, starting and ending games.</summary>
public sealed partial class Main : Node
{
    /// <summary>More would not fit below the picture.</summary>
    private const int MostRulesInList = 20;
    private const double NoServerHintSeconds = 4;
    private const string UserModsFolder = "user://mods";
    public const string UserCodeFolder = "user://csharp_mods";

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
    private readonly WeaponIcons m_Icons = new();
    private readonly TitleScreen m_Title = new();
    private readonly ColorRect m_Background = new() { Color = new Color(0.09f, 0.11f, 0.13f) };
    private readonly List<ulong> m_ServerSlots = [];
    private readonly Dictionary<ulong, string> m_SlotNames = [];
    private UserSettings m_Settings = new();
    private LanDiscoveryScanner? m_Scanner;
    private GameSession? m_Session;
    private IPEndPoint? m_LastServer;
    private string m_LastPassword = "";
    private string[] m_CodeRoots = [];
    private System.Threading.Tasks.Task? m_ModChange;
    private string m_HostPassword = "";
    private string m_Notice = "";
    private double m_SearchSeconds;
    private bool m_IsSideMenu;

    // The key that has opened the menu closes it as well.
    private string m_OpenedBy = KeyBindings.None;
    private readonly List<string> m_Bought = [];
    private uint m_BoughtInLife;
    private string[] m_ModRoots = [];
    private ModContent? m_Content;

    public ModContent Content => m_Content!;
    private ModAssets? m_MenuAssets;
    private readonly AudioStreamPlayer m_MenuClick = new() { VolumeDb = -4 };
    private readonly AudioStreamPlayer m_Sample = new() { VolumeDb = -8 };
    private ModCache m_Cache = null!;

    public TextMenu Menu => m_Menu;
    public GameSession? Session => m_Session;
    public ModCache Cache => m_Cache;
    public UserSettings Settings => m_Settings;

    public override void _Ready()
    {
        m_Settings = UserSettings.Load();
        // Packages always have the repair. Whoever starts from the repository has to repair their Godot once.
        if (!typeof(Node).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Any(mark => mark.Key == "SubnetZero.GodotFix"))
            GD.Print("Godot's C# library is not repaired and can crash the game, see tools/godot-fix/README.md");
        var layer = new CanvasLayer { Layer = 10 };
        AddChild(layer);
        layer.AddChild(m_Background);
        m_Background.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        m_Background.MouseFilter = Control.MouseFilterEnum.Ignore;
        layer.AddChild(m_Title);
        layer.AddChild(m_Connect);
        layer.AddChild(m_Menu);
        m_Connect.Cancelled += CancelConnection;
        AddChild(m_MenuClick);
        AddChild(m_Sample);
        m_Menu.Used += () =>
        {
            if (m_MenuAssets?.Sound("base:assets/sounds/menu.ogg") is AudioStream click)
            {
                m_MenuClick.Stream = click;
                m_MenuClick.Play();
            }
        };
        SharedPictures.Prepare();
        AddChild(m_Icons);

        AutoTest? test = AutoTest.FromCommandLine(this);
        if (test is null)
        {
            m_Settings.Apply();
        }
        else
        {
            m_Settings = test.CreateSettings();
            m_Settings.FixLoadouts();
            Loca.SetLanguage(m_Settings.Language);
            SkipsQuestions = !test.AnswersQuestions;
            m_KeepsEvening = false;
            AddChild(test);
        }

        KeyInput.Use(m_Settings, () => m_Session?.Client.Actions ?? []);
        Loca.KeyName = KeyInput.LabelOf;
        HudTheme.Apply(m_Settings);
        LoadInstalledMods();
        if (HandStage.FromCommandLine(mods => ModContent.LoadFolders(m_ModRoots, mods, m_CodeRoots)) is HandStage stage)
        {
            AddChild(stage);
        }

        if (FireStage.FromCommandLine(mods => ModContent.LoadFolders(m_ModRoots, mods, m_CodeRoots)) is FireStage fire)
        {
            AddChild(fire);
        }
    }

    public override void _ExitTree()
    {
        m_Scanner?.Dispose();
        m_Opening?.Cancel().Wait();
        BackgroundWork.StopAll();
        ExitGuard.Start();
        // Whatever C# has thrown away but not yet returned must go back before the engine closes. Otherwise both clean up at the same time, which crashed now and then.
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    public override void _Process(double delta)
    {
        if (m_Scanner is not null)
        {
            m_Scanner.Poll();
            m_SearchSeconds += delta;
        }

        UpdateConnection();
        if (m_Session is null)
        {
            return;
        }

        m_Session.MenuIsHigh = m_Menu.ShowsGrid;
        if (m_Session.Host?.Error is Exception error)
        {
            GD.PushError(error.ToString());
            EndSession(Loca.Text("leave.server_error", error.Message), "connect.closed");
        }
        else if (m_Session.Client.Status == ClientStatus.Disconnected)
        {
            DisconnectReason reason = m_Session.Client.Reason;
            if (reason == DisconnectReason.ModsChanged)
            {
                Rejoin();
                return;
            }

            string details = m_Session.Client.ReasonDetails;
            CSharpModMissingException? library = m_Session.Client.MissingLibrary;
            (string text, string title) = KeysOf(reason);
            EndSession(
                library is null ? reason == DisconnectReason.WrongPassword && m_LastPassword.Length == 0 ? Loca.Text("connect.needs_password") : Loca.Text(text, details)
                    : Loca.Text("leave.library_missing", library.ModId, library.Version, library.Sha256, ProjectSettings.GlobalizePath(UserCodeFolder)),
                library is null ? title : "connect.bad_mods",
                askForPassword: reason == DisconnectReason.WrongPassword,
                canRetry: m_Session.Host is null && reason is DisconnectReason.NoAnswer or DisconnectReason.ConnectionLost or DisconnectReason.ServerClosed
                    or DisconnectReason.BadMods or DisconnectReason.LibraryMissing or DisconnectReason.ServerFull);
        }

        if (m_ModChange is { IsCompleted: true } change)
        {
            m_ModChange = null;
            if (change.Exception?.InnerException is Exception problem)
            {
                m_Session?.Hud.ShowNotice(Loca.Text("mods.problem", problem.Message));
            }
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (m_Session is not null && m_Menu.IsOpen && m_IsSideMenu)
        {
            HandleSideMenu(@event);
            return;
        }

        if (m_Session is { IsLoading: true } && !m_Connect.Visible && @event is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape })
        {
            // The loading has just begun and its screen comes with the next picture. Without this the key would be lost.
            GetViewport().SetInputAsHandled();
            CancelConnection();
            return;
        }

        if (m_Session is null || m_Session.IsLoading || m_Menu.IsOpen || KeyInput.NameOf(@event) is not string pressed || (KeyInput.IsMouse(pressed) && Input.MouseMode != Input.MouseModeEnum.Captured))
        {
            return;
        }

        if (pressed == KeyBindings.Menu && m_Session.CloseEvening())
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        Action? open = pressed == KeyBindings.Menu ? ShowGameMenu : m_Session.Client.Status != ClientStatus.Connected ? null
            : KeyBindings.All.Where(key => KeyBindings.IsSame(KeyInput.Of(key.Id), pressed)).Select(key => OpenedWith(key.Id)).FirstOrDefault(action => action is not null);
        if (open is not null)
        {
            GetViewport().SetInputAsHandled();
            open();
            m_OpenedBy = m_Menu.IsOpen ? pressed : KeyBindings.None;
        }
    }

    /// <summary>What a key opens or buys in this mode, or null.</summary>
    private Action? OpenedWith(string id) => id switch
    {
        KeyIds.Manage when m_Session!.Host is not null => ShowManage,
        KeyIds.Buy when HasWeaponMenu => ShowWeaponMenu,
        KeyIds.BuyAgain when Mode.Shop => BuyAgain,
        KeyIds.BuyVest when Mode.Shop => BuyProtection,
        KeyIds.Team when Mode.ChoosesTeams => ShowTeamMenu,
        _ when HasWeaponMenu && Array.IndexOf(KeyIds.Loadouts, id) is int number and >= 0 => () => UseLoadout(number),
        _ => null,
    };

    private bool HasWeaponMenu => Mode.Shop || (Mode.FreeWeapons && !HasFixedWeapons);

    /// <summary>The script has given something that nobody can choose, for example claws. A choice would change nothing.</summary>
    private bool HasFixedWeapons => m_Session!.Client is { Alive: true } client && client.State.Melee.Weapon < client.Weapons.All.Count && client.Weapons[client.State.Melee.Weapon].Reserved;

    /// <summary>The game goes on behind these menus, so the mouse can change between the menu and the view of the player.</summary>
    private void HandleSideMenu(InputEvent @event)
    {
        if (KeyInput.NameOf(@event) is not string pressed)
        {
            return;
        }

        bool visible = Input.MouseMode == Input.MouseModeEnum.Visible;
        int loadout = HasWeaponMenu ? Array.FindIndex(KeyIds.Loadouts, id => KeyBindings.IsSame(KeyInput.Of(id), pressed)) : -1;
        if (visible && KeyInput.IsMouse(pressed) && pressed != m_OpenedBy)
        {
            // Next to the menu. The digits still belong to it.
            Input.MouseMode = Input.MouseModeEnum.Captured;
        }
        else if (KeyBindings.IsSame(KeyInput.Of(KeyIds.MenuMouse), pressed))
        {
            Input.MouseMode = visible ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
        }
        else if (pressed == m_OpenedBy)
        {
            CloseMenu();
        }
        else if (loadout >= 0)
        {
            CloseMenu();
            UseLoadout(loadout);
        }
        else
        {
            return;
        }

        GetViewport().SetInputAsHandled();
    }

    public override void _Notification(int what)
    {
        if (m_Connect.Visible && what is (int)NotificationApplicationFocusOut or (int)NotificationApplicationFocusIn)
        {
            // Nobody looks at the screen: the game begins with its menu then.
            m_LostFocus = what == NotificationApplicationFocusOut;
        }
        else if (what == NotificationApplicationFocusOut && m_Session is not null && !m_Menu.IsOpen && m_Session.InputOverride is null)
        {
            ShowGameMenu();
        }
    }

    /// <summary>The folder with the base game: next to the program, or in the repository.</summary>
    internal static string? ShippedMods => ModContent.FindModsFolder(OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("res://") : Path.GetDirectoryName(OS.GetExecutablePath())!);

    /// <summary>Finds the folders for mods and loads the switched on ones. Without the base game nothing works.</summary>
    private void LoadInstalledMods()
    {
        string user = ProjectSettings.GlobalizePath(UserModsFolder);
        Directory.CreateDirectory(user);
        string? shipped = ShippedMods;
        m_ModRoots = shipped is null ? [user] : [shipped, Path.Combine(shipped, "examples"), user];
        string code = ProjectSettings.GlobalizePath(UserCodeFolder);
        Directory.CreateDirectory(code);
        m_CodeRoots = shipped is null ? [code] : [Path.Combine(Path.GetDirectoryName(shipped)!, "csharp_mods"), code];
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
            ModContent content = ModContent.LoadFolders(m_ModRoots, mods, m_CodeRoots);
            if (content.CSharpMods.FirstOrDefault(library => !m_Settings.TrustedLibraries.ContainsKey(library.Sha256)) is CSharpMod changed)
            {
                return Loca.Text("mods.not_agreed", changed.ModId);
            }

                m_Content = content;
            m_MenuAssets = new ModAssets(content);
            m_Icons.Use(m_MenuAssets);
        }
        catch (ModException exception)
        {
            return exception.Message;
        }

        m_Cache = new ModCache(ProjectSettings.GlobalizePath("user://mod-cache"), m_Content)
        {
            MaxMegabytes = m_Settings.ModCacheMegabytes,
            MaxDownloadMegabytes = m_Settings.ModDownloadMegabytes,
            Libraries = FindTrustedLibraries(),
        };
        // During a game the texts of the server count.
        Loca.Mods = m_Session is null ? m_Content : Loca.Mods;
        m_Settings.HostMode = m_Content.Modes.ContainsKey(m_Settings.HostMode) ? m_Settings.HostMode : m_Content.Modes.Keys.First();
        m_Settings.HostMap = m_Content.Maps.ContainsKey(m_Settings.HostMap) ? m_Settings.HostMap : m_Content.Maps.Keys.First();
        return null;
    }

    /// <summary>C# mods that may run when a server needs them, switched on or not.</summary>
    private Dictionary<string, CSharpMod> FindTrustedLibraries()
    {
        var libraries = new Dictionary<string, CSharpMod>();
        foreach (string folder in ModContent.FindFolders(m_CodeRoots))
        {
            if (ReadLibrary(folder) is CSharpMod library && m_Settings.TrustedLibraries.ContainsKey(library.Sha256))
            {
                libraries[library.Sha256] = library;
            }
        }

        return libraries;
    }

    private CSharpMod? ReadLibrary(string folder)
    {
        try
        {
            (ModManifest manifest, _) = ModContent.Describe(folder, m_Settings.Language);
            if (manifest.CSharp is null)
            {
                return null;
            }

            ModFile file = ModSource.FromFolder(folder, ModOrigin.CodeFolder).Files.First(file => file.Path == manifest.CSharp.File);
            return new CSharpMod(manifest.Id, manifest.Version, Path.Combine(folder, file.Path), file.Sha256, manifest.CSharp.Runs);
        }
        catch (Exception exception) when (exception is ModException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The warning before foreign code runs for the first time. No is the first entry.</summary>
    private void AskForAgreement(CSharpMod library, Action agreed) => OpenMenu(new MenuPage(
        () => Loca.Text("mods.code_title"),
        () =>
        [
            new MenuItem(Loca.Text("mods.code_no"), () => ShowModsMenu()),
            new MenuItem(Loca.Text("mods.code_yes"), () =>
            {
                m_Settings.TrustedLibraries[library.Sha256] = library.ModId;
                agreed();
                ShowModsMenu(keepNotice: true);
            }),
        ],
        () => ShowModsMenu(),
        null,
        () => Loca.Text("mods.code_warning", library.ModId, library.Version, library.Sha256)));

    /// <summary>The running server takes over the chosen mods after this match.</summary>
    private void ChangeModsOfServer(bool now)
    {
        if (m_Session?.Host is not ServerHost host)
        {
            return;
        }

        (ModContent content, GameSettings settings, List<string> trusted) = (m_Content!, HostSettings(), m_Settings.TrustedLibraries.Keys.ToList());
        m_ModChange = System.Threading.Tasks.Task.Run(() => host.ChangeMods(content, settings, trusted, now));
        m_Settings.Save();
        CloseMenu();
    }

    public void ShowModsMenu(bool keepNotice = false)
    {
        m_Notice = keepNotice ? m_Notice : "";
        OpenMenu(new MenuPage(
            () => Loca.Text("mods.title"),
            () =>
            {
                List<MenuItem> items = ModContent.FindFolders(m_ModRoots).Where(folder => Path.GetFileName(folder) != ModContent.BaseId)
                    .Concat(ModContent.FindFolders(m_CodeRoots)).Select(ModItem).ToList();
                if (m_Session?.Host is not null)
                {
                    items.InsertRange(0, [new MenuItem(Loca.Text("mods.use_after"), () => ChangeModsOfServer(now: false)), new MenuItem(Loca.Text("mods.use_now"), () => ChangeModsOfServer(now: true))]);
                }

                return items;
            },
            () =>
            {
                m_Settings.Save();
                if (m_Session is null)
                {
                    ShowMainMenu();
                }
                else
                {
                    ShowManage();
                }
            },
            null,
            ModsNote));
    }

    private void SwitchMod(string id, bool on)
    {
        List<string> wanted = [.. m_Settings.Mods.Where(other => other != id)];
        if (on)
        {
            wanted.Add(id);
        }

        string? problem = TryLoadMods(wanted);
        m_Notice = problem is null ? "" : Loca.Text("mods.problem", problem);
        m_Settings.Mods = problem is null ? wanted : m_Settings.Mods;
    }

    private MenuItem ModItem(string folder)
    {
        string id = Path.GetFileName(folder);
        bool active = m_Settings.Mods.Contains(id);
        string name;
        try
        {
            (ModManifest manifest, string title) = ModContent.Describe(folder, m_Settings.Language);
            name = $"{title} {manifest.Version}{(manifest.CSharp is null ? "" : "   C#")}";
        }
        catch (ModException exception)
        {
            return new MenuItem($"{id}   ({Loca.Text("mods.broken")})", () => m_Notice = exception.Message);
        }

        void Switch() => SwitchMod(id, !active);

        return new MenuItem(Loca.Text(active ? "mods.on" : "mods.off", name), () =>
        {
            if (!active && ReadLibrary(folder) is CSharpMod library && !m_Settings.TrustedLibraries.ContainsKey(library.Sha256))
            {
                AskForAgreement(library, Switch);
            }
            else
            {
                Switch();
            }
        }) { Control = new MenuControl(ControlKind.Toggle, OnOff(active)) { On = active } };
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
                TitleItem("main.find", ShowFindMenu),
                TitleItem("main.host", ShowHostMenu),
                TitleItem("main.loadouts", () => ShowLoadouts(ShowMainMenu)),
                TitleItem("main.mods", () => ShowModsMenu()),
                TitleItem("main.options", ShowOptions),
            ],
            () => GetTree().Quit(),
            () => Loca.Text("main.quit"),
            () => Loca.Text("main.version", Protocol.GameVersion)) { Bare = true });
    }

    private static MenuItem TitleItem(string key, Action action) => new(Loca.Text(key), action) { Subtitle = HelpOf(key) };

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
        // A map or mode of a mod that is not here yet has no picture and no explanation.
        GameMap? map = m_Content!.Maps.GetValueOrDefault(server.Info.MapId);
        GameModeInfo? mode = m_Content.Modes.GetValueOrDefault(server.Info.ModeId);
        MenuPreview preview = new($"{server.Info.InstanceId}", server.Info.Name)
        {
            Picture = map is null ? null : PhotoOf(map),
            Map = map is null || PhotoOf(map)?.Invoke() is not null ? null : map,
            Subtitle = Loca.Text("create.playing", mode is null ? server.Info.ModeId : Loca.Text(mode.NameKey), NameOfMap(server.Info.MapId)),
            Text = string.Join("\n", new[] { mode?.DescriptionKey is string key ? Loca.Text(key) : "", map is null ? "" : ModeText.Describe(map) }.Where(text => text.Length > 0)),
            Rules = server.Info.Match is MatchInfo match ? MatchFacts.Shorten(MatchFacts.Of(match, mode, map, NameOfMap), MostRulesInList) : [],
        };
        if (!server.IsCompatible)
        {
            return new MenuItem($"{server.Info.Name}   {Loca.Text("find.version", server.Info.GameVersion)}", null, preview);
        }

        string text = Loca.Text(
            "find.entry", server.Info.Name, NameOfMap(server.Info.MapId), server.Info.Players, server.Info.MaxPlayers, Math.Max(1, Math.Round(server.PingMilliseconds)));
        (int mods, int kilobytes) = server.Missing(m_Cache);
        text += mods == 0 ? "" : $"   {Loca.Text("find.missing_mods", mods, (kilobytes / 1024.0).ToString("0.0"))}";
        if (server.IsFull)
        {
            return new MenuItem($"{text}   {Loca.Text("find.full")}", null, preview);
        }

        return new MenuItem(server.Info.HasPassword ? $"{text}   {Loca.Text("find.password")}" : text, () => Join(server), preview);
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
                var server = new IPEndPoint(address.Address, address.Port == 0 ? Protocol.DefaultGamePort : address.Port);
                if (m_Scanner?.Servers.FirstOrDefault(found => found.EndPoint.Equals(server)) is FoundServer found)
                {
                    Join(found);
                }
                else
                {
                    Join(server, "");
                }
            }
            else
            {
                m_Notice = Loca.Text("find.bad_address");
            }
        });
    }

    private void ShowGameMenu() => OpenMenu(new MenuPage(
        () => Loca.Text("game.menu"),
        () =>
        [
            new MenuItem(Loca.Text("game.resume"), CloseMenu) { Control = new MenuControl(ControlKind.Primary) },
            new MenuItem(Loca.Text("main.options"), ShowOptions),
            new MenuItem(Loca.Text("game.look"), m_Session?.Client.Status == ClientStatus.Connected ? ShowLookMenu : null),
            new MenuItem(Loca.Text("main.loadouts"), () => ShowLoadouts(ShowGameMenu)),
            new MenuItem(Loca.Text("manage.title"), m_Session?.Host is null ? null : ShowManage),
            new MenuItem(Loca.Text("game.leave"), () => EndSession("")),
        ],
        CloseMenu,
        () => Loca.Text("common.close")));

    /// <summary>Character and skins. Everything comes from the mods that are active on this server.</summary>
    public void ShowLookMenu() => OpenMenu(new MenuPage(
        () => Loca.Text("look.title"),
        () =>
        {
            ModContent content = m_Session!.Client.Content;
            var items = new List<MenuItem>();
            List<CharacterInfo> characters = [.. content.Characters.Where(entry => !entry.Reserved)];
            if (characters.Count > 0)
            {
                CharacterInfo character = characters.FirstOrDefault(entry => entry.Id == m_Settings.Character) ?? characters[0];
                items.Add(new MenuItem(Loca.Text("look.character", Loca.Text(character.NameKey)), () =>
                {
                    m_Settings.Character = Next(characters.Select(entry => entry.Id).ToList(), character.Id);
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
                () => Loca.Text("common.close"),
                () => Loca.Text("menu.mouse_show")),
            sideMenu: true);
    }

    private string NameOfMap(string id) => m_Content!.Maps.TryGetValue(id, out GameMap? map) ? Loca.Text(map.NameKey) : id;

    private static string Next(IReadOnlyList<string> values, string current)
    {
        int index = values.ToList().IndexOf(current);
        return values[(index + 1) % values.Count];
    }

    /// <param name="sideMenu">Keeps the movement in the game, only the digits belong to the menu.</param>
    /// <param name="mouse">Only for side menus: shows the mouse at once. Menus that open by themselves must not take it away.</param>
    private void OpenMenu(MenuPage page, bool sideMenu = false, bool mouse = false)
    {
        // Going from one page to the next does not change who has the mouse.
        bool visible = !sideMenu || (m_Menu.IsOpen && m_IsSideMenu ? Input.MouseMode == Input.MouseModeEnum.Visible : mouse);
        Input.MouseMode = visible ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
        m_IsSideMenu = sideMenu;
        if (m_Session is not null)
        {
            m_Session.HasControl = sideMenu;
            m_Session.MenuOpen = true;
        }

        m_Menu.Open(page);
    }

    public void CloseMenu()
    {
        m_Menu.Close();
        m_OpenedBy = KeyBindings.None;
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
}
