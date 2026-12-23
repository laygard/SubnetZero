using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Crosshair, health, ammunition, match state, messages and score table.</summary>
public sealed partial class Hud : Control
{
    private const double HitMarkerSeconds = 0.2;
    private const double MessageSeconds = 5;
    private const double NoticeSeconds = 3;
    private const double ControlsSeconds = 15;

    private readonly Label m_Health = CreateLabel(38);
    private readonly Label m_Weapon = CreateLabel(24);
    private readonly Label m_Ammo = CreateLabel(38);
    private readonly Label m_Status = CreateLabel(18);
    private readonly Label m_Host = CreateLabel(24);
    private readonly Label m_Match = CreateLabel(30);
    private readonly Label m_Center = CreateLabel(30);
    private readonly Label m_Banner = CreateLabel(46);
    private readonly Label m_Controls = CreateLabel(20);
    private readonly Label m_Messages = CreateLabel(20);
    private readonly Label m_Score = CreateLabel(24);
    private readonly Label m_ModLines = CreateLabel(22);
    private readonly SortedDictionary<string, string> m_ModTexts = [];
    private readonly Label m_Money = CreateLabel(30);
    private readonly Label m_Grenades = CreateLabel(20);
    private readonly Label m_Phase = CreateLabel(26);
    private readonly Label m_Spectated = CreateLabel(26);
    private readonly ColorRect m_Smoke = new() { Color = new Color(0.66f, 0.67f, 0.68f, 0), MouseFilter = MouseFilterEnum.Ignore };
    private readonly ColorRect m_Flash = new() { Color = new Color(1, 1, 1, 0), MouseFilter = MouseFilterEnum.Ignore };
    private string m_BannerText = "";
    private double m_BannerLeft;
    private float m_FlashLeft;
    private readonly ColorRect m_Cover = new() { Color = Colors.Black, Visible = false, MouseFilter = MouseFilterEnum.Ignore };
    private double m_CoverLeft;
    private readonly ColorRect m_Pain = new() { Color = new Color(0.8f, 0, 0, 0), MouseFilter = MouseFilterEnum.Ignore };
    private readonly List<(string Text, double Left)> m_MessageList = [];
    private string m_Notice = "";
    private double m_NoticeLeft;
    private double m_ControlsLeft = ControlsSeconds;
    private double m_HitMarkerLeft;
    private float m_CrosshairGap = 6;
    private bool m_Scoped;
    private bool m_ShowCrosshair;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        // Smoke and flash are below the texts, so health and time stay readable.
        AddChild(m_Smoke);
        m_Smoke.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(m_Cover);
        m_Cover.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(m_Flash);
        m_Flash.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(m_Pain);
        m_Pain.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Place(m_Health, LayoutPreset.BottomLeft, new Vector2(60, -100));
        Place(m_Ammo, LayoutPreset.BottomRight, new Vector2(-460, -100), new Vector2(400, 45), HorizontalAlignment.Right);
        Place(m_Weapon, LayoutPreset.BottomRight, new Vector2(-460, -140), new Vector2(400, 30), HorizontalAlignment.Right);
        Place(m_Money, LayoutPreset.BottomLeft, new Vector2(60, -148));
        Place(m_Grenades, LayoutPreset.BottomRight, new Vector2(-860, -172), new Vector2(800, 24), HorizontalAlignment.Right);
        Place(m_Phase, LayoutPreset.CenterTop, new Vector2(-450, 62), new Vector2(900, 30), HorizontalAlignment.Center);
        Place(m_Spectated, LayoutPreset.CenterBottom, new Vector2(-500, -110), new Vector2(1000, 32), HorizontalAlignment.Center);
        Place(m_Status, LayoutPreset.TopLeft, new Vector2(60, 24));
        Place(m_Host, LayoutPreset.TopLeft, new Vector2(60, 56));
        Place(m_Match, LayoutPreset.CenterTop, new Vector2(-450, 20), new Vector2(900, 36), HorizontalAlignment.Center);
        Place(m_Controls, LayoutPreset.CenterBottom, new Vector2(-500, -36), new Vector2(1000, 26), HorizontalAlignment.Center);
        Place(m_Center, LayoutPreset.Center, new Vector2(-450, 110), new Vector2(900, 40), HorizontalAlignment.Center);
        Place(m_Banner, LayoutPreset.CenterTop, new Vector2(-450, 146), new Vector2(900, 56), HorizontalAlignment.Center);
        Place(m_Messages, LayoutPreset.TopRight, new Vector2(-760, 66), new Vector2(700, 26), HorizontalAlignment.Right);
        Place(m_ModLines, LayoutPreset.CenterLeft, new Vector2(60, 60));
        Place(m_Score, LayoutPreset.Center, new Vector2(-480, -330));
        // Lines of the mode have to be readable in front of any wall.
        m_ModLines.AddThemeStyleboxOverride("normal", new StyleBoxFlat
        {
            BgColor = new Color(0, 0, 0, 0.45f),
            ContentMarginLeft = 12,
            ContentMarginRight = 12,
            ContentMarginTop = 6,
            ContentMarginBottom = 6,
        });
        m_Score.AddThemeStyleboxOverride("normal", new StyleBoxFlat
        {
            BgColor = new Color(0, 0, 0, 0.7f),
            ContentMarginLeft = 24,
            ContentMarginRight = 24,
            ContentMarginTop = 16,
            ContentMarginBottom = 16,
        });
        m_Score.Visible = false;
    }

    public void ShowState(GameClient client, string hostInfo, bool showScore, float fieldOfView, bool menuOpen)
    {
        bool connected = client.Status == ClientStatus.Connected;
        bool playing = connected && client.Match.Phase == MatchPhase.Running;
        m_Status.Text = Loca.Text("game.status", Engine.GetFramesPerSecond(), Math.Round(client.PingMilliseconds));
        // Only as long as somebody may still be waiting for the address. Later it is shown with the score.
        m_Host.Text = !menuOpen && (client.Roster.Count < 2 || showScore) ? hostInfo : "";
        m_Score.Visible = connected && (showScore || !playing) && !menuOpen;
        m_Banner.Text = "";
        m_ShowCrosshair = playing && client.Alive && client.GetDisguise(client.Session.PlayerId) is null;
        if (!connected)
        {
            m_Center.Text = LoadingText(client);
            return;
        }

        if (m_Score.Visible)
        {
            m_Score.Text = FormatScore(client);
        }

        m_ModLines.Text = menuOpen || !playing ? "" : string.Join('\n', m_ModTexts.Values);
        m_ModLines.Visible = m_ModLines.Text.Length > 0;
        m_Match.Text = FormatMatch(client);
        m_Controls.Text = m_ControlsLeft > 0 && playing ? Loca.Text(ControlsKey(client)) : "";
        if (!playing)
        {
            m_Banner.Text = FormatResult(client);
            m_Center.Text = "";
            m_Health.Text = m_Ammo.Text = m_Weapon.Text = m_Money.Text = m_Grenades.Text = m_Phase.Text = "";
            m_Scoped = false;
            QueueRedraw();
            return;
        }

        OwnStatus own = client.Own;
        bool shop = client.Content.Modes[client.Session.ModeId].Shop;
        m_Health.Text = !client.Alive ? ""
            : own.Armor > 0 ? Loca.Text(own.Helmet ? "game.health_helmet" : "game.health_armor", own.Health, own.Armor) : Loca.Text("game.health", own.Health);
        m_Money.Text = shop ? Loca.Text("game.money", Loca.Number(own.Money)) : "";
        string phase = Loca.Text($"phase.{client.Phase}");
        m_Phase.Text = m_BannerLeft > 0 || phase.StartsWith("phase.") ? "" : phase;
        m_Banner.Text = m_BannerLeft > 0 ? m_BannerText : "";
        m_Grenades.Text = client.Alive ? FormatGrenades(client) : "";
        m_Center.Text = CenterText(client);
        ShowWeapon(client, fieldOfView);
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
    public void ShowSmoke(float density) => m_Smoke.Color = m_Smoke.Color with { A = density };

    public void ShowSpectated(string name) => m_Spectated.Text = name.Length == 0 ? "" : Loca.Text("game.spectating", name);

    private static string ControlsKey(GameClient client) => client.Content.Modes[client.Session.ModeId].Shop ? "game.controls_shop"
        : !client.Content.Modes[client.Session.ModeId].FreeWeapons ? client.Session.HasTeams ? "game.controls_fixed_teams" : "game.controls_fixed"
        : client.Session.HasTeams ? "game.controls" : "game.controls_solo";

    private static string FormatGrenades(GameClient client)
    {
        var parts = new List<string>();
        for (int slot = WeaponHandling.FirstGrenadeSlot; slot <= WeaponHandling.LastSlot; slot++)
        {
            WeaponSlot content = client.State.SlotAt(slot);
            if (!content.IsEmpty && content.Magazine > 0)
            {
                string name = Loca.Text(client.Weapons[content.Weapon].NameKey);
                parts.Add(content.Magazine > 1 ? Loca.Text("game.several", content.Magazine, name) : name);
            }
        }

        return string.Join("   ", parts);
    }

    public void ShowHitMarker() => m_HitMarkerLeft = HitMarkerSeconds;

    public void ShowPain(float share) => m_Pain.Color = m_Pain.Color with { A = Mathf.Clamp(m_Pain.Color.A + (share * 0.5f), 0, 0.45f) };

    public void AddMessage(string text) => m_MessageList.Add((text, MessageSeconds));

    public void ShowNotice(string text)
    {
        m_Notice = text;
        m_NoticeLeft = NoticeSeconds;
    }

    public override void _Process(double delta)
    {
        for (int i = 0; i < m_MessageList.Count; i++)
        {
            m_MessageList[i] = (m_MessageList[i].Text, m_MessageList[i].Left - delta);
        }

        m_CoverLeft -= delta;
        m_Cover.Visible &= m_CoverLeft > 0;
        m_MessageList.RemoveAll(message => message.Left <= 0);
        m_Messages.Text = string.Join('\n', m_MessageList.TakeLast(5).Select(message => message.Text));
        m_HitMarkerLeft -= delta;
        m_NoticeLeft -= delta;
        m_BannerLeft -= delta;
        m_FlashLeft = Mathf.Max(0, m_FlashLeft - (float)delta);
        // Completely white at first, then the view slowly returns.
        m_Flash.Color = m_Flash.Color with { A = Mathf.Clamp(m_FlashLeft / 1.6f, 0, 1) };
        m_ControlsLeft -= delta;
        m_Pain.Color = m_Pain.Color with { A = Mathf.MoveToward(m_Pain.Color.A, 0, (float)delta * 0.8f) };
        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 center = Size / 2f;
        if (m_Scoped)
        {
            DrawScope(center);
        }
        else if (m_ShowCrosshair)
        {
            foreach (Vector2 direction in new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right })
            {
                Vector2 start = center + (direction * m_CrosshairGap);
                DrawLine(start - direction, start + (direction * 11), new Color(0, 0, 0, 0.7f), 4);
                DrawLine(start, start + (direction * 10), new Color(0.55f, 1f, 0.55f), 2);
            }
        }

        if (m_HitMarkerLeft > 0)
        {
            foreach (Vector2 direction in new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1) })
            {
                DrawLine(center + (direction * 8), center + (direction * 18), Colors.White, 3);
            }
        }
    }

    private void DrawScope(Vector2 center)
    {
        float radius = Size.Y * 0.47f;
        // One thick ring covers everything around the circle, whatever the screen format.
        float outer = Size.Length();
        DrawArc(center, (radius + outer) / 2, 0, Mathf.Tau, 128, Colors.Black, outer - radius, true);
        DrawLine(center - new Vector2(radius, 0), center + new Vector2(radius, 0), Colors.Black, 2);
        DrawLine(center - new Vector2(0, radius), center + new Vector2(0, radius), Colors.Black, 2);
        DrawCircle(center, 2.5f, new Color(0.9f, 0.1f, 0.1f));
    }

    private static string LoadingText(GameClient client)
    {
        if (client.Status != ClientStatus.Loading)
        {
            return Loca.Text("game.connecting");
        }

        (string mod, long received, long total) = client.Progress;
        const double megabyte = 1024 * 1024;
        return total == 0 ? Loca.Text("game.loading")
            : Loca.Text(
                "game.loading_mods", mod, (received / megabyte).ToString("0.0"), (total / megabyte).ToString("0.0"), received * 100 / total,
                client.LoadingSecondsLeft is double left ? Math.Ceiling(left) : "?");
    }

    private string CenterText(GameClient client)
    {
        if (!client.Alive && client.Life != 0)
        {
            return client.Content.Modes[client.Session.ModeId].Respawn ? Loca.Text("game.dead") : "";
        }

        if (m_NoticeLeft > 0)
        {
            return m_Notice;
        }

        return client.State.ReloadTicks > 0 ? Loca.Text("game.reloading") : client.Protected ? Loca.Text("game.protected") : "";
    }

    private void ShowWeapon(GameClient client, float fieldOfView)
    {
        Weapon weapon = client.ActiveWeapon;
        WeaponSlot slot = client.State.Active;
        bool disguised = client.GetDisguise(client.Session.PlayerId) is not null;
        m_Weapon.Text = client.Alive && !disguised ? Loca.Text(weapon.NameKey) : "";
        m_Ammo.Text = client.Alive && !disguised && weapon.Magazine > 0 && !weapon.IsGrenade ? Loca.Text("game.ammo", slot.Magazine, slot.Reserve) : "";
        m_Scoped = client.Alive && client.State.Zoomed;
        float spread = WeaponHandling.SpreadOf(client.State, weapon, client.Session.Movement);
        float pixels = Mathf.Tan(spread) / Mathf.Tan(Mathf.DegToRad(fieldOfView) / 2) * Size.Y / 2;
        m_CrosshairGap = Mathf.Lerp(m_CrosshairGap, 4 + Mathf.Min(pixels, 160), 0.35f);
    }

    private static string FormatMatch(GameClient client)
    {
        MatchState match = client.Match;
        if (match.Phase == MatchPhase.Result)
        {
            return Loca.Text("result.next", match.SecondsLeft);
        }

        string time = match.SecondsLeft > 0 ? $"{match.SecondsLeft / 60}:{match.SecondsLeft % 60:00}" : "";
        if (client.Content.Modes[client.Session.ModeId].Secret)
        {
            return time;
        }

        int own = client.Roster.FirstOrDefault(entry => entry.PlayerId == client.Session.PlayerId).Kills;
        int best = client.Roster.Select(entry => (int)entry.Kills).DefaultIfEmpty().Max();
        string score = client.Session.HasTeams
            ? Loca.Text("game.score_teams", time, match.BlueKills, match.RedKills)
            : Loca.Text("game.score_solo", time, own, best);
        return match.Goal > 0 ? $"{score}   {Loca.Text("game.goal", match.Goal)}" : score;
    }

    private static string FormatResult(GameClient client)
    {
        ushort winner = client.Match.Winner;
        if (winner == 0)
        {
            return Loca.Text("result.draw");
        }

        return client.Session.HasTeams
            ? Loca.Text(winner == 1 ? "result.blue" : "result.red")
            : Loca.Text("result.player", client.Roster.FirstOrDefault(entry => entry.PlayerId == winner).Name ?? "?");
    }

    private static string FormatScore(GameClient client)
    {
        const int MaxRows = 20;
        // Everybody would ask why all numbers are zero.
        bool secret = client.Content.Modes[client.Session.ModeId].Secret && client.Match.Phase == MatchPhase.Running;
        var text = new StringBuilder(Loca.Text(secret ? "score.header_secret" : "score.header"));
        IEnumerable<RosterEntry> sorted = client.Roster.OrderByDescending(entry => entry.Kills).ThenBy(entry => entry.Deaths);
        foreach (IGrouping<byte, RosterEntry> team in sorted.GroupBy(entry => entry.Team).OrderBy(group => group.Key))
        {
            if (team.Key != 0)
            {
                text.Append($"\n\n{Loca.Text(team.Key == 1 ? "team.blue" : "team.red")}");
            }

            foreach (RosterEntry entry in team.Take(client.Session.HasTeams ? MaxRows / 2 : MaxRows))
            {
                string mark = entry.PlayerId == client.Session.PlayerId ? ">" : " ";
                text.Append($"\n{mark}{entry.Name,-27}{(secret ? "" : entry.Kills),5}{(secret ? "" : entry.Deaths),8}{(entry.IsBot ? Loca.Text("score.bot") : entry.PingMilliseconds.ToString()),6}");
            }
        }

        return text.ToString();
    }

    private static Label CreateLabel(int fontSize)
    {
        var label = new Label { MouseFilter = MouseFilterEnum.Ignore };
        label.AddThemeFontOverride("font", TextMenu.MenuFont);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
        label.AddThemeConstantOverride("outline_size", 6);
        return label;
    }

    /// <summary>The label is as wide as its text. A long text grows to both sides or to the left, never out of the screen.</summary>
    private void Place(Label label, LayoutPreset preset, Vector2 offset, Vector2 size = default, HorizontalAlignment alignment = HorizontalAlignment.Left)
    {
        AddChild(label);
        label.SetAnchorsPreset(preset);
        (float origin, label.GrowHorizontal) = alignment switch
        {
            HorizontalAlignment.Center => (offset.X + (size.X / 2), GrowDirection.Both),
            HorizontalAlignment.Right => (offset.X + size.X, GrowDirection.Begin),
            _ => (offset.X, GrowDirection.End),
        };
        label.OffsetLeft = label.OffsetRight = origin;
        label.OffsetTop = offset.Y;
        label.OffsetBottom = offset.Y + size.Y;
        label.HorizontalAlignment = alignment;
    }
}
