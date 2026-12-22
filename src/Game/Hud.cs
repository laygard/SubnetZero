using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Crosshair, health, messages and score table.</summary>
public sealed partial class Hud : Control
{
    private const double HitMarkerSeconds = 0.2;
    private const double MessageSeconds = 5;

    private readonly Label m_Health = CreateLabel(38);
    private readonly Label m_Status = CreateLabel(20);
    private readonly Label m_Host = CreateLabel(30);
    private readonly Label m_Center = CreateLabel(30);
    private readonly Label m_Messages = CreateLabel(20);
    private readonly Label m_Score = CreateLabel(24);
    private readonly List<(string Text, double Left)> m_MessageList = [];
    private double m_HitMarkerLeft;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Place(m_Health, LayoutPreset.BottomLeft, new Vector2(60, -100));
        Place(m_Status, LayoutPreset.TopLeft, new Vector2(60, 24));
        Place(m_Host, LayoutPreset.TopLeft, new Vector2(60, 60));
        Place(m_Center, LayoutPreset.Center, new Vector2(-600, 90), new Vector2(1200, 0), HorizontalAlignment.Center);
        Place(m_Messages, LayoutPreset.TopRight, new Vector2(-760, 24), new Vector2(700, 0), HorizontalAlignment.Right);
        Place(m_Score, LayoutPreset.Center, new Vector2(-420, -360));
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

    public void ShowState(GameClient client, string hostInfo, bool showScore)
    {
        bool connected = client.Status == ClientStatus.Connected;
        m_Health.Text = connected ? Loca.Text("game.health", client.Health) : "";
        m_Status.Text = Loca.Text("game.status", Engine.GetFramesPerSecond(), Math.Round(client.PingMilliseconds));
        m_Host.Text = hostInfo;
        m_Center.Text = !connected ? Loca.Text("game.connecting") : client.Alive || client.Life == 0 ? "" : Loca.Text("game.dead");
        m_Score.Visible = showScore && connected;
        if (m_Score.Visible)
        {
            m_Score.Text = FormatScore(client.Roster);
        }
    }

    public void ShowHitMarker()
    {
        m_HitMarkerLeft = HitMarkerSeconds;
        QueueRedraw();
    }

    public void AddMessage(string text) => m_MessageList.Add((text, MessageSeconds));

    public override void _Process(double delta)
    {
        for (int i = 0; i < m_MessageList.Count; i++)
        {
            m_MessageList[i] = (m_MessageList[i].Text, m_MessageList[i].Left - delta);
        }

        m_MessageList.RemoveAll(message => message.Left <= 0);
        m_Messages.Text = string.Join('\n', m_MessageList.TakeLast(6).Select(message => message.Text));
        if (m_HitMarkerLeft > 0)
        {
            m_HitMarkerLeft -= delta;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        Vector2 center = Size / 2f;
        foreach (Vector2 direction in new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right })
        {
            DrawLine(center + (direction * 5), center + (direction * 14), Colors.Black, 4);
            DrawLine(center + (direction * 6), center + (direction * 13), Colors.LightGreen, 2);
        }

        if (m_HitMarkerLeft > 0)
        {
            foreach (Vector2 direction in new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1) })
            {
                DrawLine(center + (direction * 8), center + (direction * 18), Colors.White, 3);
            }
        }
    }

    private static string FormatScore(IReadOnlyList<RosterEntry> roster)
    {
        var text = new StringBuilder(Loca.Text("score.header"));
        foreach (RosterEntry entry in roster.OrderByDescending(entry => entry.Kills).ThenBy(entry => entry.Deaths))
        {
            text.Append($"\n{entry.Name,-28}{entry.Kills,5}{entry.Deaths,8}{entry.PingMilliseconds,6}");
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

    private void Place(Label label, LayoutPreset preset, Vector2 offset, Vector2 size = default, HorizontalAlignment alignment = HorizontalAlignment.Left)
    {
        AddChild(label);
        label.SetAnchorsPreset(preset);
        label.OffsetLeft = offset.X;
        label.OffsetTop = offset.Y;
        label.OffsetRight = offset.X + size.X;
        label.OffsetBottom = offset.Y + size.Y;
        label.HorizontalAlignment = alignment;
    }
}
