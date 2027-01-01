using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>
/// Plays the acceptance test of phase 1 with two real game instances:
/// one hosts, the other finds it by LAN search, joins, walks and shoots.
/// "tour" shows the arena with several simulated players and takes pictures, "tactical" a round of the tactical mode,
/// "gungame" bots in that mode and "armory" the newer weapons, "fun" those of the mod, "watcher" that rule, "ttt", "prophunt", "hill" and "flag" those modes, "effects" the power-ups and what they do.
/// "mods" agrees to the mod in C# from --code-mod and changes to it while a match is running.
/// Start with: godot -- --autotest host|join|tour|tactical|gungame|armory|fun|watcher|ttt|prophunt|hill|flag|effects|killcam|shield|mods|freibad|karawanserei|fischerdorf|switch|wadi|pegelturm|borgo|freight_yard|skigebiet|flugzeughalle|uboot|manage|menus|infos|loading|shaders|speed [--screenshots folder]
/// </summary>
public sealed partial class AutoTest : Node
{
    private const string CodeMod = "example_streak";
    private const double TimeoutSeconds = 90;
    private const double TourTimeoutSeconds = 300;
    private const double SpeedTimeoutSeconds = 900;

    /// <summary>A guest who came late may need another match to see the host walk.</summary>
    private const double HostWaitSeconds = 35;

    private readonly Main m_Main;
    private readonly string m_Role;
    private readonly bool m_Hosting;
    private readonly Tour? m_Tour;
    private readonly string? m_ScreenshotFolder;
    private readonly HashSet<string> m_Screenshots = [];
    private Vector3? m_OtherStart;
    private double m_Time;
    private double m_DoneAt = double.MaxValue;
    private bool m_Started;
    private bool m_SawOtherMove;
    private bool m_WasHit;
    private bool m_ReachedLane;
    private bool m_SawResult;
    private double? m_ServerSeenAt;
    private int m_ModStep;
    private double m_NextModStep = 1;

    private AutoTest(Main main, string role, string? screenshotFolder)
    {
        m_Role = role;
        Protocol.PatienceForTests = double.Parse(Argument("--patience") ?? "0", System.Globalization.CultureInfo.InvariantCulture);
        // It only measures. Without a graphics card drawing would hide everything else.
        RenderingServer.RenderLoopEnabled = role != "blast" || RenderingServer.GetCurrentRenderingMethod() != "gl_compatibility";
        m_Tour = role is "tour" or "tactical" or "gungame" or "armory" or "fun" or "watcher" or "ttt" or "prophunt" or "infection" or "waves" or "duel" or "hill" or "flag" or "effects" or "killcam" or "shield" or "grenades" or "walls" or "leftovers" or "glass" or "blast" or "damage" or "speed" or "plates" or "streaks" or "evening" || Tour.MapViews.ContainsKey(role) ? new Tour(main, isShort: Argument("--short") is not null, role) : null;
        m_Main = main;
        m_Hosting = role == "host";
        m_ScreenshotFolder = screenshotFolder;
    }

    /// <summary>These begin with medium and only go up once they are playing. Without a graphics card the start alone would take minutes.</summary>
    private bool RaisesQualityLater => m_Role is "walls" or "glass" or "blast" || Tour.MapViews.ContainsKey(m_Role);

    public UserSettings CreateSettings() => new()
    {
        PlayerName = m_Hosting ? "Hosti" : "Gast",
        HostName = "Autotest",
        Language = Argument("--language") ?? "de",
        Quality = Argument("--quality") switch { "high" or "ultra" when RaisesQualityLater => 1, "ultra" => 3, "high" => 2, "medium" => 1, _ => 0 },
        // For example "--graphics upscaling=2,grass=0", on top of the quality.
        GraphicsChanges = (Argument("--graphics") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(change => change.Split('=')).ToDictionary(change => change[0], change => int.Parse(change[1], System.Globalization.CultureInfo.InvariantCulture)),
        VSync = m_Role != "speed",
        HostMode = m_Role == "manage" ? "base:team_deathmatch" : m_Tour is null ? "base:deathmatch" : m_Role switch { "tactical" or "armory" => "base:tactical", "gungame" => "base:gungame", "ttt" => "base:ttt", "prophunt" => "base:prop_hunt", "infection" => "base:infection", "waves" => "base:waves", "duel" => "base:duel", "hill" => "base:king_of_the_hill", "flag" => "base:capture_the_flag", "killcam" or "shield" or "grenades" or "streaks" or "evening" => "base:deathmatch", _ => "base:team_deathmatch" },
        HostMap = m_Role == "manage" ? "base:arena" : m_Role == "loading" ? LoadingMap : m_Tour is null ? "base:testhall" : Argument("--map") ?? (Tour.MapViews.ContainsKey(m_Role) ? $"base:{m_Role}" : m_Role is "tactical" or "armory" ? "base:power_plant" : "base:arena"),
        HostRules = m_Role switch
        {
            "tactical" => new() { ["base:tactical"] = new() { Values = new() { ["start_money"] = 9000, ["buy_time"] = 16 } } },
            "armory" => new()
            {
                ["base:tactical"] = new() { Values = new() { ["start_money"] = 100000, ["max_money"] = 100000 }, Allowed = ["base:crossbow", "base:grenade_launcher", "base:flamethrower"] },
            },
            // Long enough for a picture of the free camera.
            "freibad" => new() { ["base:team_deathmatch"] = new() { Values = new() { ["respawn_time"] = 30 } } },
            // Without a graphics card there are only a few pictures per second.
            "killcam" => new() { ["base:deathmatch"] = new() { Values = new() { ["kill_cam_time"] = 6, ["respawn_time"] = 16 } } },
            "shield" => new() { ["base:deathmatch"] = new() { Values = new() { ["max_health"] = 500 } } },
            // Two short waves, the second with a leader, and enough health to see both.
            "waves" => new() { ["base:waves"] = new() { Values = new() { ["waves"] = 2, ["waves_boss"] = 2, ["waves_enemies"] = 2, ["waves_helpers"] = 3, ["waves_health"] = 30, ["waves_pause"] = 30, ["max_health"] = 10000 } } },
            // Six players, so two of them have no opponent at first. Bots fight as well, otherwise there would be nothing to watch.
            "duel" => new() { ["base:duel"] = new() { Values = new() { ["duel_wins"] = 1, ["duel_final_wins"] = 2, ["duel_bots"] = 0, ["duel_signup"] = 12, ["duel_pause"] = 12, ["duel_ready"] = 12, ["duel_reveal"] = 1 } } },
            "watcher" => new() { ["base:team_deathmatch"] = new() { Values = new() { ["watcher"] = 1, ["watcher_time"] = 120, ["watcher_effect_time"] = 30, ["endless_ammo"] = 1, ["reloading"] = 1, ["kill_cam"] = 0, ["spawn_protection"] = 0, ["respawn_time"] = 15 } } },
            "ttt" => new() { ["base:ttt"] = new() { Values = new() { ["prepare_time"] = 12 } } },
            _ => [],
        },
        HostBots = m_Role switch { "blast" => 15, "tactical" => 10, "gungame" => 7, "hill" or "flag" => 9, "infection" => 11, "duel" => 5, "effects" => 6, "fun" => 3, "watcher" => 4, "killcam" or "streaks" or "evening" => 7, "loading" => 7, "mods" => 3, "manage" => 4, _ => 0 },
        HostKillLimit = m_Tour is null && m_Role is not ("mods" or "manage" or "loading") ? 1 : 30,
        // Only the host switches these on. The guest has to get everything from the host.
        Mods = m_Role == "fun" ? ["fun"] : m_Role is "waves" or "duel" ? [] : m_Hosting || m_Tour is not null ? ["example_weapon", "example_skin", "example_character", "example_double_jump", "example_map"] : [],
        Primary = m_Role switch { "fun" => "fun:confetti_cannon", "manage" => "base:rifle_allround", _ => "" },
        Melee = m_Role == "fun" ? "fun:rubber_chicken" : "",
        Character = m_Hosting ? "example_character:robot" : "",
        Skins = m_Tour is null ? [] : new() { ["base:pistol_revolver"] = "example_skin:revolver_gold" },
    };

    /// <summary>Only one test looks at the rules before the first match. The others play at once.</summary>
    public bool AnswersQuestions => m_Role == "infos";

    public static AutoTest? FromCommandLine(Main main)
    {
        string[] arguments = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(arguments, "--autotest");
        if (index < 0 || index + 1 >= arguments.Length)
        {
            return null;
        }

        if (Argument("--code-mod") is string mod)
        {
            // The way a player installs it: by hand into the folder of the user.
            string target = Path.Combine(ProjectSettings.GlobalizePath(Main.UserCodeFolder), CodeMod);
            foreach (string file in Directory.GetFiles(mod, "*", SearchOption.AllDirectories))
            {
                string copy = Path.Combine(target, Path.GetRelativePath(mod, file));
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(file, copy, overwrite: true);
            }
        }

        return new AutoTest(main, arguments[index + 1], Argument("--screenshots"));
    }

    /// <summary>Leaves something out to measure what it costs. Only in tests, a player without hedges would see everybody.</summary>
    /// <summary>It fails if a shader was not prepared.</summary>
    internal static bool IsLoadingTest { get; } = Argument("--autotest") == "loading";

    internal static bool Switch(string name) => OS.GetCmdlineUserArgs() is string[] arguments && arguments.Contains("--autotest") && arguments.Contains(name);

    internal static string? Argument(string name)
    {
        string[] arguments = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(arguments, name);
        return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
    }

    public override void _Process(double delta)
    {
        m_Time += delta;
        if (m_Time > (m_Tour is null && m_Role is not ("manage" or "loading" or "infos" or "shaders") ? TimeoutSeconds : m_Role == "speed" ? SpeedTimeoutSeconds : TourTimeoutSeconds))
        {
            Finish(false, $"timeout; other moved: {m_SawOtherMove}, was hit: {m_WasHit}, menu: {m_Main.Menu.ShownText}, connecting: {m_Main.Connecting.ShownText}");
            return;
        }

        if (m_Tour is not null)
        {
            if (m_Tour.Update(delta, Screenshot))
            {
                string? missing = m_Main.Session?.MissingForRays();
                Finish(missing is null, missing is null ? "all pictures taken" : $"the rays miss {missing}");
            }

            return;
        }

        if (m_Role == "mods")
        {
            DriveMods();
            return;
        }

        if (m_Role == "manage")
        {
            DriveManage();
            return;
        }

        if (m_Role == "menus")
        {
            DriveCreate();
            return;
        }

        if (m_Role == "infos")
        {
            DriveInfos();
            return;
        }

        // Fills the cache of the engine for the packages, see tools/release/shaders.sh.
        if (m_Role == "shaders")
        {
            if (!m_Started && m_Time > 1)
            {
                m_Started = true;
                m_Main.StartHosting();
            }

            m_DoneAt = m_Main.Session?.KnowsShaders == true ? Math.Min(m_DoneAt, m_Time + 1) : m_DoneAt;
            if (m_Time > m_DoneAt)
            {
                Finish(true, "the cache has every program");
            }

            return;
        }

        if (m_Role == "loading")
        {
            DriveLoading();
            return;
        }

        if (m_Main.Session is null)
        {
            DriveMenus();
            return;
        }

        m_Main.Session.InputOverride ??= Drive;
        Observe(m_Main.Session);
        if (m_Time >= m_DoneAt)
        {
            GameClient client = m_Main.Session.Client;
            bool complete = client.Content.Characters.Count(character => !character.Reserved) == 3 && client.Content.Mods.Count == 6;
            IReadOnlyList<string> silent = m_Main.Session.FindSilentSounds();
            if (silent.Count > 0)
            {
                Finish(false, $"no sound in {string.Join(", ", silent)}");
                return;
            }

            Finish(complete, $"search, join, mods ({client.Progress.Received / 1024} KB loaded), movement, hits and match end; ping {client.PingMilliseconds:F1} ms");
        }
    }

    /// <summary>Uses the menus like a player: warning, agreement, hosting, other mods in the running game.</summary>
    private void DriveMods()
    {
        if (m_Time < m_NextModStep)
        {
            return;
        }

        m_NextModStep = m_Time + 1;
        GameClient? client = m_Main.Session?.Client;
        bool playing = m_Main.IsPlaying && client!.Alive;
        switch (m_ModStep)
        {
            case 0:
                if (!Directory.Exists(Path.Combine(ProjectSettings.GlobalizePath(Main.UserCodeFolder), CodeMod)))
                {
                    // Without it the test would look for its entry in the menu until the time is over.
                    Finish(false, "start it with --code-mod examples/example_streak/bin/example_streak");
                    return;
                }

                m_Main.ShowModsMenu();
                break;
            case 1:
                Screenshot("menu");
                break;
            case 2 when SelectLine("C#"):
                break;
            case 3:
                if (!m_Main.Menu.ShownText.Contains(Loca.Text("mods.code_yes")) || m_Main.Settings.Mods.Count > 0)
                {
                    Finish(false, $"no warning: {m_Main.Menu.ShownText}");
                }

                Screenshot("warning");
                break;
            case 4 when SelectLine(Loca.Text("mods.code_yes")):
                break;
            case 5 when m_Main.Settings.Mods.Contains(CodeMod):
                // Agreed to, but the match starts without it.
                SelectLine("C#");
                break;
            case 6 when m_Main.Settings.Mods.Count == 0:
                m_Main.StartHosting();
                break;
            case 7 when playing && client!.Content.Mods.Count == 1:
                m_Main.ShowModsMenu();
                break;
            case 8 when SelectLine("C#"):
                break;
            case 9 when m_Main.Settings.Mods.Contains(CodeMod):
                Screenshot("in-game");
                break;
            case 10 when SelectLine(Loca.Text("mods.use_now")):
                break;
            case 11 when playing && client!.Content.Mods.Any(mod => mod.Id == CodeMod):
                m_NextModStep = m_Time + 3;
                break;
            case 12:
                Screenshot("changed");
                break;
            case 13:
                // The bots may have won in the meantime, that does not matter here.
                bool running = client?.Status == ClientStatus.Connected && m_Main.Session!.Host is { Error: null };
                Finish(running, "warning, agreement and change of mods in the running game");
                break;
            default:
                return;
        }

        m_ModStep++;
    }

    /// <summary>Chooses the first entry with this text, on the next page if necessary.</summary>
    private bool SelectLine(string text)
    {
        string? line = m_Main.Menu.ShownText.Split('\n').FirstOrDefault(line => line.Length > 0 && char.IsAsciiDigit(line[0]) && line.Contains(text));
        m_Main.Menu.Select(line is null ? 9 : line[0] - '0');
        return line is not null;
    }

    private void DriveMenus()
    {
        if (m_Started && m_Main.Connecting.HasProblem)
        {
            Finish(false, $"disconnected: {m_Main.Connecting.ShownText}");
            return;
        }

        if (m_Time < 1 || m_Main.Connecting.Visible)
        {
            return;
        }

        Screenshot("main-menu");
        if (m_Time < 2)
        {
            return;
        }

        if (m_Hosting)
        {
            if (!m_Started)
            {
                m_Started = true;
                m_Main.Menu.Select(2);
                Screenshot("host-menu");
            }
            else if (m_Time > 3)
            {
                // The same match as last time, past its settings, and then its start.
                string shown = m_Main.Menu.ShownText;
                m_Main.Menu.Select(shown.Contains(Loca.Text("create.settings_title")) || shown.Contains(Loca.Text("create.modifiers_title")) ? 1 : 3);
            }

            return;
        }

        if (!m_Started)
        {
            m_Started = true;
            m_Main.Menu.Select(1);
        }
        else if (m_Main.Menu.ShownText.Contains("2. Autotest"))
        {
            Screenshot("server-list");
            m_ServerSeenAt ??= m_Time;
            if (m_Time > m_ServerSeenAt + 1.5)
            {
                m_Main.Menu.Select(2);
            }
        }
    }

    private void Observe(GameSession session)
    {
        GameClient client = session.Client;
        if (!m_Main.IsPlaying)
        {
            return;
        }

        PlayerSnapshot? other = client.GetRemotePlayers().Cast<PlayerSnapshot?>().FirstOrDefault();
        if (other is { Alive: true } visible)
        {
            Vector3 position = WorldView.ToGodot(visible.Position);
            m_OtherStart ??= position;
            m_SawOtherMove |= position.DistanceTo(m_OtherStart.Value) > 2;
        }

        m_WasHit |= client.Health < client.Session.MaxHealth;
        ushort self = client.Session.PlayerId;
        bool ownHit = session.ReceivedHits.Any(hit => hit.ShooterId == self);
        bool ownKill = session.ReceivedHits.Any(hit => hit.ShooterId == self && hit.Killed);
        if (m_ReachedLane)
        {
            Screenshot("in-game");
        }

        if (ownHit && client.Match.Phase == MatchPhase.Running)
        {
            Screenshot("hit");
        }

        if (client.Match.Phase == MatchPhase.Result)
        {
            Screenshot("result");
            m_SawResult = true;
        }

        bool done = m_SawResult && m_SawOtherMove && (m_Hosting ? m_WasHit && session.ReceivedHits.Any(hit => hit.Killed) : ownKill);
        if (done && m_DoneAt == double.MaxValue)
        {
            m_DoneAt = m_Time + (m_Hosting ? HostWaitSeconds : 2);
        }
        else if (done && m_Hosting && client.Roster.Count < 2)
        {
            // The guest has everything and is gone.
            m_DoneAt = m_Time;
        }
    }

    /// <summary>Walks to the free lane of the test hall. There the guest shoots at the host.</summary>
    private (InputButtons Buttons, float Yaw, float Pitch, byte Slot) Drive(GameClient client)
    {
        System.Numerics.Vector3 position = client.State.Position;
        var wall = new System.Numerics.Vector3(-17.5f, 0, 0);
        var target = m_Hosting ? new System.Numerics.Vector3(-13, 0, 0) : wall;
        if (!client.Alive)
        {
            m_ReachedLane = false;
            return default;
        }

        bool onLane = MathF.Abs(position.Z) < 0.5f && position.X < -10;
        System.Numerics.Vector3 way = (onLane ? target : wall) - position;
        way.Y = 0;
        if (way.Length() > 0.4f)
        {
            // Along the outer walls first: from the far side that is around all obstacles.
            if (!onLane && position.X > -16 && MathF.Abs(position.Z) < 13.8f)
            {
                way = new System.Numerics.Vector3(0, 0, position.Z >= 0 ? 1 : -1);
            }
            else if (!onLane && position.X > -17.2f)
            {
                way = new System.Numerics.Vector3(-1, 0, 0);
            }

            return (InputButtons.Forward, MathF.Atan2(-way.X, -way.Z), 0, 1);
        }

        m_ReachedLane = true;
        PlayerSnapshot? other = client.GetRemotePlayers().Cast<PlayerSnapshot?>().FirstOrDefault(player => player is { Alive: true });
        if (other is not { } visible)
        {
            return (InputButtons.None, client.State.Yaw, 0, 1);
        }

        System.Numerics.Vector3 aim = System.Numerics.Vector3.Normalize(
            visible.Position + new System.Numerics.Vector3(0, 1.1f, 0) - client.State.EyePosition);
        bool clear = MathF.Abs(visible.Position.Z) < 1 && visible.Position.X < -10;
        InputButtons buttons = !m_Hosting && clear ? InputButtons.Fire : InputButtons.None;
        return (buttons, MathF.Atan2(-aim.X, -aim.Z), MathF.Asin(aim.Y), 1);
    }

    private async void Screenshot(string name)
    {
        if (m_ScreenshotFolder is null || !m_Screenshots.Add(name))
        {
            return;
        }

        await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        string path = $"{m_ScreenshotFolder}/{m_Role}-{name}.png";
        Image image = GetViewport().GetTexture().GetImage();
        Error error = image.SavePng(path);
        double draws = Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
        double triangles = Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
        double memory = Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / (1024 * 1024);
        GD.Print($"screenshot {path}: {error}, {CountColors(image)} colors, {draws:0} draw calls, {triangles / 1000:0}k triangles, {memory:0} MB of video memory");
        CheckLayout(name);
    }

    /// <summary>A crashed renderer or missing world shows up as an almost empty picture.</summary>
    private static int CountColors(Image image)
    {
        var colors = new HashSet<uint>();
        for (int y = 0; y < image.GetHeight(); y += 7)
        {
            for (int x = 0; x < image.GetWidth(); x += 7)
            {
                colors.Add(image.GetPixel(x, y).ToRgba32());
            }
        }

        return colors.Count;
    }

    /// <summary>Reports texts outside of the screen and overlapping texts, whatever part of the display or menu they belong to.</summary>
    private void CheckLayout(string name)
    {
        Rect2 screen = GetViewport().GetVisibleRect();
        List<(string Text, Rect2 Area)> texts = m_Main.FindChildren("*", nameof(Label), true, false).OfType<Label>()
            .Where(label => label.IsVisibleInTree() && label.Text.Length > 0).Select(label => (label.Text, label.GetGlobalRect()))
            .Concat(m_Main.FindChildren("*", nameof(Button), true, false).OfType<Button>()
                .Where(button => button.IsVisibleInTree() && button.Text.Length > 0).Select(button => (button.Text, button.GetGlobalRect()))).ToList();
        for (int i = 0; i < texts.Count; i++)
        {
            (string text, Rect2 area) = texts[i];
            GD.Print($"layout {name}: {area} \"{text.Split('\n')[0]}\"");
            if (!screen.Encloses(area))
            {
                GD.PushError($"layout {name}: \"{text}\" is outside of {screen}");
            }

            // Lines that only touch each other are fine.
            foreach ((string other, _) in texts.Skip(i + 1).Where(other => other.Area.Grow(-0.5f).Intersects(area)))
            {
                GD.PushError($"layout {name}: \"{text}\" overlaps \"{other}\"");
            }
        }

        foreach (MenuPane pane in m_Main.FindChildren("*", nameof(PanelContainer), true, false).OfType<MenuPane>().Where(pane => pane.IsVisibleInTree() && !screen.Encloses(pane.GetGlobalRect())))
        {
            GD.PushError($"layout {name}: the picture of the menu is outside of the screen, {pane.GetGlobalRect()}");
        }

        if (m_Main.Session is GameSession session && session.Hud.Size != screen.Size)
        {
            GD.PushError($"layout {name}: the crosshair is not centered, HUD size is {session.Hud.Size}");
        }
    }

    private void Finish(bool passed, string message)
    {
        GD.Print($"AUTOTEST {m_Role} {(passed ? "PASSED" : "FAILED")}: {message}");
        SetProcess(false);
        ExitGuard.Code = passed ? 0 : 1;
        GetTree().Quit(ExitGuard.Code);
    }
}
