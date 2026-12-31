using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>The way from the menu into a game, and back out of it.</summary>
public sealed partial class Main
{
    /// <summary>The screen has to be seen before anything takes time.</summary>
    private const int PicturesBeforeStart = 2;

    private readonly ConnectScreen m_Connect = new();

    // What is known about the server before it answers, from the search or from the own menu.
    private Destination m_Destination = new("");
    private Opening? m_Opening;
    private bool m_LostFocus;

    /// <summary>The rules are read, now the player chooses a team.</summary>
    private bool m_ChoosesTeam;

    /// <summary>Begins without waiting for anybody to read, for automatic tests.</summary>
    public bool SkipsQuestions { get; set; }

    /// <param name="Players">Null if nobody has counted them.</param>
    private sealed record Destination(string Address, string Name = "", string? MapId = null, string? ModeId = null, int? Players = null, int MaxPlayers = 0, double? Ping = null, bool IsOwn = false, MatchInfo? Match = null)
    {
        public static Destination Of(FoundServer server) => new(
            AddressOf(server.EndPoint), server.Info.Name, server.Info.MapId, server.Info.ModeId, server.Info.Players, server.Info.MaxPlayers, server.PingMilliseconds, Match: server.Info.Match);

        public static string AddressOf(IPEndPoint server) => server.Port == Protocol.DefaultGamePort ? server.Address.ToString() : server.ToString();
    }

    /// <summary>A game that begins as soon as the server of this computer runs, if there is one.</summary>
    private sealed class Opening(IPEndPoint? server, string password, Task<ServerHost>? host, ServerHost? running)
    {
        public IPEndPoint? Server => server;
        public string Password => password;
        public Task<ServerHost>? Host => host;
        public ServerHost? Running => running;
        public Task Pictures { get; } = SharedPictures.Prepare();
        public int Shown { get; set; }

        /// <summary>The player has already been in this game. Everybody waits for everybody then, so there are no questions.</summary>
        public bool IsAgain { get; init; }

        /// <summary>Nobody wants it any more. A server that is still starting stops as soon as it runs.</summary>
        public Task Cancel()
        {
            running?.Dispose();
            return host?.ContinueWith(task =>
            {
                if (task.IsCompletedSuccessfully)
                {
                    task.Result.Dispose();
                }

                _ = task.Exception;
            }, TaskScheduler.Default) ?? Task.CompletedTask;
        }
    }

    public ConnectScreen Connecting => m_Connect;

    /// <summary>In the world of a server, and nothing covers it.</summary>
    public bool IsPlaying => m_Session is { IsLoading: false, Client.Status: ClientStatus.Connected } && !m_Connect.Visible;

    public void Join(IPEndPoint server, string password) => Join(server, password, new Destination(Destination.AddressOf(server)));

    private void Join(IPEndPoint server, string password, Destination destination)
    {
        StopSearch();
        m_Destination = destination;
        Open(new Opening(server, password, null, null));
    }

    private void Join(FoundServer server)
    {
        if (!server.Info.HasPassword)
        {
            Join(server.EndPoint, "", Destination.Of(server));
            return;
        }

        StopSearch();
        (m_LastServer, m_Destination) = (server.EndPoint, Destination.Of(server));
        m_Connect.Show(DescribeConnection());
        AskForPassword(Loca.Text("connect.needs_password"));
    }

    public void StartHosting()
    {
        m_Settings.Save();
        StopSearch();
        (GameSettings settings, ModContent content, List<string> trusted) = (HostSettings(), m_Content!, [.. m_Settings.TrustedLibraries.Keys]);
        string eveningFile = ProjectSettings.GlobalizePath(EveningFile);
        m_Destination = new Destination("", m_Settings.HostName, settings.MapId, settings.ModeId, MaxPlayers: settings.MaxPlayers, IsOwn: true);
        Open(new Opening(null, m_HostPassword, Task.Run(() => ServerHost.Start(settings, content, log: text => GD.Print(text), trustedLibraries: trusted,
            evening: new Evening(eveningFile, text => GD.Print(text)))), null));
    }

    /// <summary>The server goes on with other mods.</summary>
    private void Rejoin()
    {
        ServerHost? host = m_Session!.ReleaseHost();
        RemoveSession();
        // The map and the mode may be others now. The server says so in a moment.
        m_Destination = m_Destination with { MapId = null, ModeId = null, Players = null, Match = null };
        Open(new Opening(m_LastServer, m_LastPassword, null, host) { IsAgain = true });
    }

    private void Open(Opening opening)
    {
        m_Opening = opening;
        m_LostFocus = false;
        m_Menu.Close();
        m_OpenedBy = KeyBindings.None;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        m_Connect.Show(DescribeConnection());
    }

    private void UpdateConnection()
    {
        if (m_Opening is Opening opening)
        {
            if (++opening.Shown > PicturesBeforeStart && opening.Pictures.IsCompleted && opening.Host is not { IsCompleted: false })
            {
                m_Opening = null;
                Begin(opening);
            }
        }
        else if (m_Session is { IsLoading: false } && m_Connect.Visible && !m_Connect.HasProblem)
        {
            m_Connect.FadeOut();
            if (m_LostFocus && !m_Menu.IsOpen && m_Session.InputOverride is null)
            {
                ShowGameMenu();
            }
            else if (!m_Menu.IsOpen)
            {
                Input.MouseMode = Input.MouseModeEnum.Captured;
            }

            m_LostFocus = false;
        }

        if (m_Opening is not null || m_Session is { IsLoading: true })
        {
            m_Connect.Show(DescribeConnection());
        }
    }

    private void Begin(Opening opening)
    {
        ServerHost? host = opening.Running;
        IPEndPoint? server = opening.Server;
        if (opening.Host is Task<ServerHost> starting)
        {
            if (!starting.IsCompletedSuccessfully)
            {
                Exception? problem = starting.Exception?.InnerException;
                if (problem is not (SocketException or IOException or ModException))
                {
                    GD.PushError(problem?.ToString() ?? "");
                }

                EndSession(Loca.Text("host.failed", problem?.Message ?? ""), "connect.no_start");
                return;
            }

            host = starting.Result;
            server = new IPEndPoint(IPAddress.Loopback, host.Port);
        }

        (m_LastServer, m_LastPassword) = (server!, opening.Password);
        // The computer of the host sends anyway. There is no use in doing it twice.
        var transfer = new TransferOptions(m_Settings.ShareMods && host is null);
        m_Session = new GameSession(new GameClient(server!, m_Settings.PlayerName, opening.Password, m_Cache, transfer: transfer) { PlayerKey = m_Settings.PlayerKey, BuildsWorld = true }, host, m_Settings) { AsksFirst = !opening.IsAgain && !SkipsQuestions };
        m_ChoosesTeam = false;
        m_Session.MenuRequested += ShowScriptMenu;
        AddChild(m_Session);
        m_Background.Visible = false;
        m_Title.Visible = false;
    }

    /// <summary>Everything that is known at this moment, for the screen.</summary>
    private ConnectView DescribeConnection()
    {
        GameClient? client = m_Session?.Client;
        SessionInfo? known = client?.KnownSession;
        bool hasContent = client is { CanBuildWorld: true } or { Status: ClientStatus.Connected };
        ModContent content = hasContent ? client!.Content : m_Content!;
        string? mapId = known?.MapId ?? m_Destination.MapId;
        string? modeId = known?.ModeId ?? m_Destination.ModeId;
        // A map or mode of a mod that is not here yet has no picture and no explanation.
        GameModeInfo? mode = modeId is null ? null : content.Modes.GetValueOrDefault(modeId);
        bool changesMap = m_Session?.IsChangingMap == true;
        GameMap? map = mapId is null ? null : content.Maps.GetValueOrDefault(mapId);
        MatchInfo? match = known is null ? m_Destination.Match : known.Match;
        string NameOf(string id) => content.Maps.TryGetValue(id, out GameMap? other) ? Loca.Text(other.NameKey) : id;
        var view = new ConnectView
        {
            Address = m_Destination.Address.Length > 0 ? m_Destination.Address : m_Destination.Name,
            Server = known?.ServerName ?? m_Destination.Name,
            Details = DescribePlayers(changesMap ? client : null),
            MapId = mapId,
            Map = map,
            Rules = match is null ? [] : MatchFacts.Of(match, mode, map, NameOf),
            Mode = mode,
            Content = content,
            OnlyMap = changesMap,
        };
        if (hasContent)
        {
            float share = m_Session!.LoadingProgress;
            long loaded = client!.Progress.Total;
            if (m_Session.WaitsForPlayer)
            {
                view = view with { Question = m_ChoosesTeam ? AskForTeam(client) : new ConnectQuestion("", "", [new(Loca.Text("connect.ok"), "", () => LeaveRules(client))]) };
            }

            return view with
            {
                Stage = ConnectStage.Map, Share = share, StageText = Loca.Text(m_Session.WaitsForPlayer ? "connect.ready" : m_Session.TakesLonger ? "connect.preparing_first" : m_Session.IsPreparingGraphics ? "connect.preparing" : "connect.building"), StageDetails = m_Session.TakesLonger && m_Session.PreparingSeconds > 0 ? Loca.Text("connect.seconds", m_Session.PreparingSeconds) : Loca.Text("connect.percent", (int)(share * 100)),
                ModsResult = loaded == 0 ? Loca.Text("connect.mods_here") : Loca.Text("connect.mods_loaded", Megabytes(loaded)),
            };
        }

        if (client?.Status != ClientStatus.Loading)
        {
            return view with { Stage = ConnectStage.Connect, StageText = Loca.Text(m_Opening is not null && m_Destination.IsOwn ? "connect.starting" : "connect.connecting") };
        }

        (string mod, long received, long total) = client.Progress;
        return total == 0 ? view with { Stage = ConnectStage.Mods, StageText = Loca.Text("connect.checking") }
            : view with
            {
                Stage = ConnectStage.Mods, Share = (float)received / total, StageText = Loca.Text("connect.loading_mod", mod),
                StageDetails = client.LoadingSecondsLeft is double left ? Loca.Text("connect.megabytes_left", Megabytes(received), Megabytes(total), Math.Ceiling(left)) : Loca.Text("connect.megabytes", Megabytes(received), Megabytes(total)),
            };
    }

    private void LeaveRules(GameClient client)
    {
        if (client.Mode.ChoosesTeams)
        {
            m_ChoosesTeam = true;
        }
        else
        {
            m_Session!.Enter();
        }
    }

    private ConnectQuestion AskForTeam(GameClient client)
    {
        // Where everybody looks the same, only the colors tell the teams apart.
        bool hasSides = client.AttackingTeam != 0 && client.Mode.Character is null && client.Content.Characters.Any(character => character.Side is not null);
        byte first = client.AttackingTeam is 1 or 2 ? client.AttackingTeam : (byte)1;
        ConnectChoice ChoiceOf(byte team)
        {
            List<RosterEntry> others = [.. client.Roster.Where(entry => entry.Team == team && entry.PlayerId != client.Session.PlayerId)];
            int bots = others.Count(entry => entry.IsBot);
            bool open = client.CanStartIn(team);
            string color = Loca.Text(team == 1 ? "connect.team_blue" : "connect.team_red");
            string count = !open ? Loca.Text("connect.team_full") : bots == 0 ? Loca.Text("connect.team_players", others.Count) : Loca.Text("connect.team_bots", others.Count - bots, bots);
            return hasSides ? new(Loca.Text(team == client.AttackingTeam ? "connect.attackers" : "connect.defenders"), $"{color}: {count}", open ? () => m_Session!.Enter(team) : null)
                : new(color, count, open ? () => m_Session!.Enter(team) : null);
        }

        return new ConnectQuestion(Loca.Text("team.title"), Loca.Text("connect.team_text"),
            [ChoiceOf(first), ChoiceOf((byte)(3 - first)), new(Loca.Text("team.auto"), Loca.Text("connect.team_auto"), () => m_Session!.Enter())]);
    }

    private static string Megabytes(long bytes) => Loca.Decimal(bytes / (1024.0 * 1024));

    /// <param name="running">In a running game its own numbers are newer than those from the search.</param>
    private string DescribePlayers(GameClient? running)
    {
        if (m_Destination.IsOwn && running is null)
        {
            return Loca.Text("connect.own", m_Destination.MaxPlayers);
        }

        int? players = running?.Roster.Count ?? m_Destination.Players;
        double? ping = m_Destination.IsOwn ? null : running?.PingMilliseconds ?? m_Destination.Ping;
        string text = players is null ? "" : m_Destination.MaxPlayers > 0 ? Loca.Text("connect.players", players, m_Destination.MaxPlayers) : Loca.Text("connect.players_only", players);
        return ping is null ? text : $"{text}   {Loca.Text("connect.ping", Math.Max(1, Math.Round(ping.Value)))}".Trim();
    }

    /// <summary>Escape on the loading screen, at any time.</summary>
    private void CancelConnection()
    {
        if (m_Session is { IsChangingMap: true })
        {
            // Leaving would end the match for everybody if this is the host. The menu asks first.
            ShowGameMenu();
            return;
        }

        EndSession("");
    }

    /// <summary>Leaves the game, for automatic tests.</summary>
    public void CloseGame() => EndSession("");

    private void RemoveSession()
    {
        m_Session?.QueueFree();
        m_Session = null;
    }

    /// <param name="message">Why it is over. Without one the player wanted it and gets back to the menu.</param>
    /// <param name="title">Key of the same in two or three words.</param>
    private void EndSession(string message, string title = "connect.ended", bool askForPassword = false, bool canRetry = false)
    {
        ConnectView view = DescribeConnection();
        m_Opening?.Cancel();
        m_Opening = null;
        RemoveSession();
        m_Background.Visible = true;
        m_Title.Visible = true;
        m_Menu.Close();
        if (message.Length == 0)
        {
            m_Connect.Close();
            ShowMainMenu();
            return;
        }

        Input.MouseMode = Input.MouseModeEnum.Visible;
        if (!m_Connect.Visible)
        {
            // It ended in the middle of a match, long after the loading.
            m_Connect.Show(view with { HasBegun = true });
        }

        if (askForPassword)
        {
            AskForPassword(message);
            return;
        }

        m_Connect.Show(new ConnectProblem(Loca.Text(title), message, canRetry ? () => Join(m_LastServer!, m_LastPassword, m_Destination) : null));
    }

    /// <summary>Also covers servers joined by address, where only the server itself says that it wants one.</summary>
    private void AskForPassword(string message)
    {
        m_Menu.Close();
        Input.MouseMode = Input.MouseModeEnum.Visible;
        m_Connect.Show(new ConnectProblem(Loca.Text("connect.password"), message, Password: password => Join(m_LastServer!, password, m_Destination)));
    }

    private static (string Text, string Title) KeysOf(DisconnectReason reason) => reason switch
    {
        DisconnectReason.NoAnswer => ("leave.no_answer", "connect.no_answer"),
        DisconnectReason.ServerClosed => ("leave.server_closed", "connect.closed"),
        DisconnectReason.WrongVersion => ("leave.wrong_version", "connect.wrong_version"),
        DisconnectReason.WrongPassword => ("leave.wrong_password", "connect.password"),
        DisconnectReason.ServerFull => ("leave.server_full", "connect.full"),
        DisconnectReason.InvalidName => ("leave.invalid_name", "connect.no_name"),
        DisconnectReason.Kicked => ("leave.kicked", "connect.kicked"),
        DisconnectReason.BadMods => ("leave.bad_mods", "connect.bad_mods"),
        _ => ("leave.connection_lost", "connect.ended"),
    };
}
