using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>What the player sees after the own death.</summary>
/// <param name="Name">Whoever is watched, empty for the free camera or if there is nobody.</param>
public readonly record struct GhostState(string Name, bool CanSwitch, bool CanFly, bool Flying);

/// <summary>Everything in front of the world. The groups are in files of their own, this one decides when each of them is shown.</summary>
public sealed partial class Hud : Control
{
    private const double NoticeSeconds = 3;
    private const double ControlsSeconds = 15;
    private const float BlindSeconds = 0.4f;
    private const float FullArcShare = 0.4f;
    private const float StatusGap = 16;
    private const float BannerTop = 182;
    private const float ResultTop = 146;
    private const float TableTop = -330;
    private const float TableGap = 8;
    private const float SmokeCover = 0.85f;

    private readonly UserSettings m_Settings;
    private readonly WeaponIcons m_Icons = new();
    private readonly SortedDictionary<string, string> m_ModTexts = [];

    // Covers the whole screen whatever the size of the display is.
    private readonly ColorRect m_Smoke = new() { Color = Colors.Transparent, MouseFilter = MouseFilterEnum.Ignore };
    private float m_SmokeDensity;
    private readonly ColorRect m_Flash = new() { Color = new Color(1, 1, 1, 0), MouseFilter = MouseFilterEnum.Ignore };
    private readonly ColorRect m_Cover = new() { Color = Colors.Black, Visible = false, MouseFilter = MouseFilterEnum.Ignore };
    private readonly HudEdge m_Edge;
    private readonly HudCenter m_Middle;
    private readonly HudMarkers m_Markers;
    private readonly HudEvening m_Evening = new();

    // Made again when the look changes, so every part only has to know the colors at its beginning.
    private Control m_Parts = new();
    private HudRadar m_Radar = null!;
    private HudMatch m_Match = null!;
    private HudFeed m_Feed = null!;
    private HudVitals m_Vitals = null!;
    private HudEffects m_Effects = null!;
    private HudAir m_Air = null!;
    private HudFlood m_Flood = null!;
    private readonly HudBreath m_Breath = new();
    private HudLoadout m_Loadout = null!;
    private HudGhost m_Ghost = null!;
    private HudKillCam m_KillCam = null!;
    private HudStreak m_Streak = null!;
    private HudBracket m_Bracket = null!;
    private Label m_Status = null!;
    private Label m_Host = null!;
    private Label m_Phase = null!;
    private Label m_MarkerStatus = null!;

    /// <summary>For a second place that has something to say, for example the other flag.</summary>
    private Label m_SecondStatus = null!;
    private Label m_Banner = null!;
    private Label m_Center = null!;
    private Label m_Controls = null!;
    private Label m_ModLines = null!;
    private Label m_Score = null!;
    private string m_BannerText = "";
    private string m_ResultBanner = "";
    private double m_BannerLeft;
    private float m_FlashLeft;
    private double m_CoverLeft;
    private string m_Notice = "";
    private double m_NoticeLeft;
    private double m_ControlsLeft = ControlsSeconds;
    private double m_Delta;
    private string? m_FireMode;

    public Hud(UserSettings settings)
    {
        m_Settings = settings;
        m_Edge = new HudEdge(settings);
        m_Middle = new HudCenter(settings);
        m_Markers = new HudMarkers(settings);
    }

    /// <summary>Silhouettes of weapons, also for the menus.</summary>
    public WeaponIcons Icons => m_Icons;

    /// <summary>The awards at the end of an evening.</summary>
    public HudEvening Evening => m_Evening;

    /// <summary>For weapons that can fire in several ways. Null shows what the weapon does by itself.</summary>
    public string? FireMode
    {
        get => m_FireMode;
        set => m_FireMode = m_Loadout.FireMode = value;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        AddChild(m_Icons);
        // Smoke, flash and the red edge are below everything else, so health and time stay readable.
        foreach (Control layer in new Control[] { m_Smoke, m_Breath, m_Cover, m_Flash, m_Edge, m_Markers, m_Middle })
        {
            AddChild(layer);
            layer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }

        HudTheme.Apply(m_Settings);
        Build();
        AddChild(m_Evening);
        m_Evening.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Resized += Fit;
    }

    /// <summary>Takes over changed options. Short messages that are on the screen at this moment get lost.</summary>
    public void ApplySettings()
    {
        HudTheme.Apply(m_Settings);
        Build();
    }

    private void Build()
    {
        m_Parts.QueueFree();
        m_Parts = new Control { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(m_Parts);
        MoveChild(m_Parts, m_Evening.GetParent() == this ? m_Evening.GetIndex() : -1);
        m_Radar = new HudRadar();
        m_Match = new HudMatch();
        m_Feed = new HudFeed(m_Icons) { Shown = true };
        m_Vitals = new HudVitals();
        m_Effects = new HudEffects();
        m_Air = new HudAir();
        m_Flood = new HudFlood();
        m_Loadout = new HudLoadout(m_Icons) { FireMode = m_FireMode };
        m_Ghost = new HudGhost();
        m_KillCam = new HudKillCam(m_Icons);
        m_Streak = new HudStreak();
        m_Bracket = new HudBracket();
        foreach (HudPart part in new HudPart[] { m_Radar, m_Match, m_Feed, m_Vitals, m_Effects, m_Air, m_Flood, m_Loadout, m_Ghost, m_KillCam, m_Streak, m_Bracket })
        {
            m_Parts.AddChild(part);
        }

        m_Status = Place(15, LayoutPreset.TopLeft, new Vector2(30, 318), color: HudTheme.Dim);
        m_Host = Place(20, LayoutPreset.TopLeft, new Vector2(30, 344));
        m_Phase = Place(22, LayoutPreset.CenterTop, new Vector2(0, 146), HorizontalAlignment.Center, HudTheme.Accent);
        m_MarkerStatus = Place(22, LayoutPreset.CenterTop, new Vector2(0, 146), HorizontalAlignment.Center, Colors.White);
        m_SecondStatus = Place(22, LayoutPreset.CenterTop, new Vector2(StatusGap, 146), color: Colors.White);
        m_Banner = Place(38, LayoutPreset.CenterTop, new Vector2(0, BannerTop), HorizontalAlignment.Center);
        m_Center = Place(26, LayoutPreset.Center, new Vector2(0, 120), HorizontalAlignment.Center);
        m_Controls = Place(17, LayoutPreset.CenterBottom, new Vector2(0, -212), HorizontalAlignment.Center);
        // Ends above the messages in the middle and grows upwards, so that both can be as wide as they like.
        m_ModLines = Place(20, LayoutPreset.CenterLeft, new Vector2(28, 106));
        m_ModLines.GrowVertical = GrowDirection.Begin;
        m_Score = Place(22, LayoutPreset.Center, new Vector2(0, TableTop), HorizontalAlignment.Center);
        // The columns of the table need letters of the same width.
        m_Score.AddThemeFontOverride("font", TextMenu.MenuFont);
        m_Score.HorizontalAlignment = HorizontalAlignment.Left;
        StyleBoxFlat table = HudTheme.Panel(HudTheme.Accent, Mathf.Max(HudTheme.Opacity, 0.85f), 20);
        m_Score.AddThemeStyleboxOverride("normal", table);
        // Lines of the mode have to be readable in front of any wall.
        StyleBoxFlat lines = HudTheme.Panel(margin: 8);
        (lines.ContentMarginLeft, lines.ContentMarginRight) = (14, 16);
        m_ModLines.AddThemeStyleboxOverride("normal", lines);
        m_Score.Visible = m_ModLines.Visible = false;
        Fit();
    }

    /// <summary>The parts are placed on a screen of their own that is smaller or larger by the chosen factor.</summary>
    private void Fit()
    {
        m_Parts.Scale = Vector2.One * m_Settings.HudScale;
        m_Parts.Size = Size / m_Settings.HudScale;
    }

    private Label Place(int size, LayoutPreset preset, Vector2 offset, HorizontalAlignment alignment = HorizontalAlignment.Left, Color? color = null)
    {
        Label label = HudTheme.CreateLabel(size, color, outline: true);
        m_Parts.AddChild(label);
        label.SetAnchorsPreset(preset);
        // The label is as wide as its text. A long text grows to both sides, never out of the screen.
        label.HorizontalAlignment = alignment;
        label.GrowHorizontal = alignment == HorizontalAlignment.Center ? GrowDirection.Both : GrowDirection.End;
        label.OffsetLeft = label.OffsetRight = offset.X;
        label.OffsetTop = label.OffsetBottom = offset.Y;
        return label;
    }

    /// <summary>Models of the mods of this server, for the silhouettes.</summary>
    public void UseAssets(ModAssets assets) => m_Icons.Use(assets);

    /// <param name="ghost">Null while the player is alive or has just died.</param>
    /// <param name="fullMenu">A menu for which the game stops, so nothing else has to be seen.</param>
    /// <param name="highMenu">A menu that begins right below the score.</param>
    public void ShowState(GameClient client, string hostInfo, bool showScore, in HudView view, bool menuOpen, bool fullMenu, bool highMenu, GhostState? ghost, KillCamState? killCam = null)
    {
        bool connected = client.Status == ClientStatus.Connected;
        bool playing = connected && client.Match.Phase == MatchPhase.Running;
        m_Evening.Follow(client.Match, connected && !menuOpen && killCam is null);
        m_Parts.Visible = !fullMenu && !m_Evening.Visible;
        m_Status.Text = Loca.Text("game.status", Engine.GetFramesPerSecond(), Math.Round(client.PingMilliseconds));
        // Only as long as somebody may still be waiting for the address. Later it is shown with the score.
        m_Host.Text = !menuOpen && (client.Roster.Count < 2 || showScore) ? hostInfo : "";
        // A tournament is about who meets whom, so its tree takes the place of the table until everything is over.
        bool tree = playing && client.Bracket is not null && (showScore || client.Bracket.Open) && !menuOpen && killCam is null;
        bool table = connected && (showScore || !playing) && !tree && !menuOpen && killCam is null;
        if (tree)
        {
            m_Bracket.Show(client.Bracket!, client.Roster, client.Session.PlayerId);
        }

        m_Bracket.Shown = tree;
        // The tree reaches to the left edge, where both of them stand.
        m_Status.Visible = m_Host.Visible = !menuOpen && !tree;
        m_Score.Visible = table;
        m_Match.Shown = connected && killCam is null;
        if (killCam is not null)
        {
            // The bar of the replay stands in the same place, so there is no time to fade.
            m_Match.Vanish();
        }
        else
        {
            m_KillCam.Vanish();
        }

        m_KillCam.Shown = connected && killCam is not null && !menuOpen;
        // It would shine through the values of the weapon.
        m_Feed.Shown = killCam is null && !highMenu;
        m_Streak.Shown = playing && killCam is null && !table && !tree && !menuOpen;
        if (!connected)
        {
            m_Center.Text = m_Banner.Text = m_Phase.Text = m_MarkerStatus.Text = m_SecondStatus.Text = m_Controls.Text = "";
            m_Markers.Show([], view, false);
            m_ModLines.Visible = false;
            m_Bracket.Shown = m_Air.Shown = m_Flood.Shown = m_Radar.Shown = m_Effects.Shown = m_Vitals.Shown = m_Loadout.Shown = m_Ghost.Shown = m_KillCam.Shown = false;
            m_Middle.Show(client, view, false);
            return;
        }

        if (HudTheme.UseTeam(client.Session.HasTeams ? client.Team : (byte)0))
        {
            Build();
            return;
        }

        if (table)
        {
            m_Score.Text = FormatScore(client);
        }

        m_ModLines.Text = menuOpen || tree || !playing ? "" : string.Join('\n', m_ModTexts.Values);
        m_ModLines.Visible = m_ModLines.Text.Length > 0;
        m_Controls.Text = m_ControlsLeft > 0 && playing && client.Alive && !client.State.Effects.Unarmed && !menuOpen && !tree ? Loca.Text(ControlsKey(client)) : "";
        m_Match.Show(client, highMenu);
        ShowOwn(client, view, playing && killCam is null && !tree, menuOpen, ghost);

        if (killCam is KillCamState replay)
        {
            // Nothing of the own life may fade behind the texts of the replay.
            foreach (HudPart part in new HudPart[] { m_Radar, m_Vitals, m_Effects, m_Air, m_Flood, m_Loadout, m_Ghost, m_Feed, m_Streak, m_Bracket })
            {
                part.Vanish();
            }

            m_KillCam.Show(replay);
            m_Middle.ShowReplay(replay);
            m_Markers.Show([], view, false);
            m_Phase.Text = m_MarkerStatus.Text = m_Controls.Text = m_Center.Text = "";
            m_ModLines.Visible = false;
            // The result stands below the bar.
            ShowBannerText(client, playing);
            return;
        }

        string phase = Loca.Text($"phase.{client.Phase}");
        // A menu covers the middle of the screen, so its messages move up.
        m_Phase.Text = playing && menuOpen && m_NoticeLeft > 0 ? m_Notice
            : !playing || tree || m_BannerLeft > 0 || phase.StartsWith("phase.", StringComparison.Ordinal) ? "" : phase;
        // What the mode says about a place stands where its phase would be.
        ShowStatus(playing && !menuOpen && !tree && m_Phase.Text.Length == 0 ? [.. client.Markers.Where(entry => entry.Status.Length > 0).OrderBy(entry => entry.Id, StringComparer.Ordinal).Take(2)] : []);
        m_Markers.Show(client.OtherMarkers, view, playing && !table && !tree && !menuOpen);
        ShowBannerText(client, playing);
        if (tree)
        {
            // It says the same itself.
            m_Banner.Text = "";
        }

        m_Center.Text = playing && !table && !tree && !menuOpen ? CenterText(client, ghost is not null) : "";
    }

    /// <summary>One text stands in the middle, two stand side by side.</summary>
    private void ShowStatus(MarkerMessage[] markers)
    {
        void Fill(Label label, MarkerMessage? marker)
        {
            label.Text = marker is null ? "" : Loca.Message(marker.Status);
            label.SelfModulate = marker is null ? Colors.White : HudTheme.MarkerColor(marker.Color);
        }

        bool two = markers.Length > 1;
        m_MarkerStatus.GrowHorizontal = two ? GrowDirection.Begin : GrowDirection.Both;
        m_MarkerStatus.OffsetLeft = m_MarkerStatus.OffsetRight = two ? -StatusGap : 0;
        Fill(m_MarkerStatus, markers.FirstOrDefault());
        Fill(m_SecondStatus, two ? markers[1] : null);
    }

    private void ShowOwn(GameClient client, in HudView view, bool playing, bool menuOpen, GhostState? ghost)
    {
        bool alive = playing && client.Alive;
        bool disguised = client.GetDisguise(client.Session.PlayerId) is not null;
        GameModeInfo mode = client.Mode;
        // The dead see nothing on the small map that they could tell the others.
        m_Radar.Shown = alive && !menuOpen;
        m_Vitals.Shown = alive;
        m_Effects.Shown = alive && client.Effects.Count > 0;
        m_Effects.Show(client.Effects);
        m_Air.Shown = alive && client.Own.Air < 1;
        m_Flood.Shown = playing && !menuOpen;
        m_Flood.Show(client.Water, client.WaterSecondsLeft);
        m_Breath.Show(alive ? client.Own.Air : 1, client.Health / (float)Math.Max(1, client.Session.MaxHealth));
        m_Loadout.Shown = alive && !disguised;
        m_Ghost.Shown = playing && ghost is not null && !menuOpen;
        m_Middle.Show(client, view, alive && !disguised);
        m_Edge.ShowHealth(alive ? client.Health / (float)Math.Max(1, client.Session.MaxHealth) : 0);
        if (alive)
        {
            m_Radar.Show(client, view, m_FlashLeft > BlindSeconds || m_SmokeDensity > 0.5f || m_Cover.Visible, m_Delta);
            m_Vitals.Show(client.Own, client.Session.MaxHealth, m_Delta);
            m_Air.Show(client.Own.Air, m_Delta);
            m_Loadout.Show(client, mode.Shop, m_Delta);
        }
        else if (ghost is GhostState state)
        {
            m_Ghost.Show(state.Name, state.CanSwitch, state.CanFly, state.Flying, client.Own.RespawnSeconds);
        }
    }

    /// <summary>A line that a mod keeps on the screen. An empty text removes it.</summary>
    public void SetModLine(string key, string text)
    {
        if (text.Length == 0)
        {
            m_ModTexts.Remove(key);
        }
        else
        {
            m_ModTexts[key] = text;
        }
    }

    /// <summary>Large text for a few seconds, for example at the end of a round.</summary>
    public void ShowBanner(string text, float seconds)
    {
        m_BannerText = text;
        m_BannerLeft = seconds;
    }

    /// <summary>The texts stay readable, only the world disappears.</summary>
    public void ShowCover(Color color, float seconds)
    {
        m_Cover.Color = color with { A = 1 };
        m_CoverLeft = seconds;
        m_Cover.Visible = seconds > 0;
    }

    public void ShowFlash(float seconds) => m_FlashLeft = Mathf.Max(m_FlashLeft, seconds);

    /// <param name="density">0 to 1, how thick the smoke is around the eyes.</param>
    /// <param name="color">What it looks like from inside.</param>
    public void ShowSmoke(float density, Color color)
    {
        m_SmokeDensity = density;
        // The cloud itself hides what is more than a step away. This is for what is closer than that.
        m_Smoke.Color = color with { A = density * SmokeCover };
    }

    public void ShowHitMarker(HitKind kind) => m_Middle.Mark(kind);

    /// <summary>The player has lost health, for whatever reason.</summary>
    /// <param name="damage">Share of the whole health.</param>
    /// <param name="health">Share that is left.</param>
    public void ShowPain(float damage, float health) => m_Edge.Hit(damage, health);

    /// <summary>Shows where the damage came from.</summary>
    public void ShowDamageFrom(float bearing, float damage) => m_Middle.AddArc(bearing, Mathf.Clamp(damage / FullArcShare, 0.15f, 1));

    /// <summary>A new life begins without the traces of the last one.</summary>
    public void ForgetDamage()
    {
        m_Middle.Clear();
        m_Edge.Clear();
    }

    public void AddKill(KillEntry kill) => m_Feed.Add(kill);

    public void ShowStreak(StreakCall call) => m_Streak.Show(call);

    public void AddMessage(string text) => m_Feed.Add(text);

    public void ShowNotice(string text)
    {
        m_Notice = text;
        m_NoticeLeft = NoticeSeconds;
    }

    public override void _Process(double delta)
    {
        m_Delta = delta;
        m_CoverLeft -= delta;
        m_Cover.Visible &= m_CoverLeft > 0;
        m_NoticeLeft -= delta;
        m_BannerLeft -= delta;
        m_ControlsLeft -= delta;
        m_FlashLeft = Mathf.Max(0, m_FlashLeft - (float)delta);
        // Completely white at first, then the view slowly returns.
        m_Flash.Color = m_Flash.Color with { A = Mathf.Clamp(m_FlashLeft / 1.6f, 0, 1) };
    }

    private static string ControlsKey(GameClient client) => client.Mode.Shop ? "game.controls_shop"
        // Claws and the like come from the script, there is nothing to choose or to throw.
        : client.State.Melee.Weapon < client.Weapons.All.Count && client.Weapons[client.State.Melee.Weapon].Reserved ? "game.controls_fixed"
        : !client.Mode.FreeWeapons ? client.Mode.ChoosesTeams ? "game.controls_fixed_teams" : "game.controls_fixed"
        : client.Mode.ChoosesTeams ? "game.controls" : "game.controls_solo";

    private string CenterText(GameClient client, bool ghost)
    {
        if (!client.Alive && client.Life != 0 && !ghost)
        {
            return client.Mode.Respawn ? Loca.Text("game.dead") : "";
        }

        return m_NoticeLeft > 0 ? m_Notice : client.Alive && client.Protected ? Loca.Text("game.protected") : "";
    }

    /// <summary>After the match nothing else stands below the score. The table begins below the text, however many lines that has.</summary>
    private void ShowBannerText(GameClient client, bool playing)
    {
        m_Banner.Text = BannerText(client, playing);
        float top = playing ? BannerTop : ResultTop;
        m_Banner.OffsetTop = m_Banner.OffsetBottom = top;
        float lowest = m_Banner.Text.Length > 0 ? top + m_Banner.GetCombinedMinimumSize().Y + TableGap - (m_Parts.Size.Y / 2) : TableTop;
        m_Score.OffsetTop = m_Score.OffsetBottom = Mathf.Max(TableTop, lowest);
    }

    private string BannerText(GameClient client, bool playing)
    {
        if (!playing)
        {
            m_ResultBanner = m_BannerText;
        }
        else if (m_ResultBanner.Length > 0)
        {
            // What explained the result does not belong to the next match, a new banner does.
            m_BannerLeft = m_BannerText == m_ResultBanner ? 0 : m_BannerLeft;
            m_ResultBanner = "";
        }

        string banner = m_BannerLeft > 0 ? m_BannerText : "";
        // Against bots the script knows why it is over, for example that everybody is down.
        return playing ? banner : client.Mode.BotSettings.Count > 0 && banner.Length > 0 ? $"{FormatResult(client)}\n{banner}" : FormatResult(client);
    }

    private static string FormatResult(GameClient client)
    {
        ushort winner = client.Match.Winner;
        if (winner == 0)
        {
            return Loca.Text("result.draw");
        }

        if (client.Mode.BotSettings.Count > 0)
        {
            return Loca.Text(winner == 1 ? "result.together_won" : "result.together_lost");
        }

        return client.Session.HasTeams && !client.Mode.PlayerWins
            ? Loca.Text(winner == 1 ? "result.blue" : "result.red")
            : Loca.Text("result.player", client.Roster.FirstOrDefault(entry => entry.PlayerId == winner).Name ?? "?");
    }

    private static string FormatScore(GameClient client)
    {
        const int MaxRows = 20;
        // Everybody would ask why all numbers are zero.
        bool secret = client.Mode.Secret && client.Match.Phase == MatchPhase.Running;
        var text = new StringBuilder(Loca.Text(secret ? "score.header_secret" : "score.header"));
        // In a tournament kills say little: duels can be drawn, and who comes far has fought more often.
        IReadOnlyDictionary<ushort, int>? places = client.Bracket?.Places();
        int PlaceOf(RosterEntry entry) => places is null ? 0 : places.GetValueOrDefault(entry.PlayerId, int.MaxValue);
        string NameOf(RosterEntry entry) => places is null ? entry.Name : places.TryGetValue(entry.PlayerId, out int place) ? $"{place,2}. {TextRules.Clean(entry.Name, 23)}" : $"    {TextRules.Clean(entry.Name, 23)}";
        IEnumerable<RosterEntry> sorted = client.Roster.OrderBy(PlaceOf).ThenByDescending(entry => entry.Kills).ThenBy(entry => entry.Deaths);
        foreach (IGrouping<byte, RosterEntry> team in sorted.GroupBy(entry => entry.Team).OrderBy(group => group.Key))
        {
            if (team.Key != 0)
            {
                text.Append($"\n\n{ModeText.TeamName(client.Mode, team.Key)}");
            }

            foreach (RosterEntry entry in team.Take(client.Session.HasTeams ? MaxRows / 2 : MaxRows))
            {
                string mark = entry.PlayerId == client.Session.PlayerId ? ">" : " ";
                text.Append($"\n{mark}{NameOf(entry),-27}{(secret ? "" : entry.Kills),5}{(secret ? "" : entry.Deaths),8}{(entry.IsBot ? Loca.Text("score.bot") : entry.PingMilliseconds.ToString()),6}");
            }
        }

        return text.ToString();
    }
}
