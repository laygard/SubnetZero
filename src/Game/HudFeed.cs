using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <param name="Killer">Empty if it was nobody.</param>
/// <param name="Weapon">Null for somebody who has drowned.</param>
/// <param name="Own">Whether the player has to do with it.</param>
public sealed record KillEntry(string Killer, byte KillerTeam, Weapon? Weapon, bool Headshot, string Victim, byte VictimTeam, bool Own);

/// <summary>Who has killed whom with what, and other short messages. Every line disappears by itself.</summary>
public sealed partial class HudFeed : HudPart
{
    private const double LineSeconds = 5.5;
    private const double FadeSeconds = 0.6;
    private const double AppearSeconds = 0.15;
    private const int MostLines = 5;
    private const float PartWidth = 900;

    private readonly WeaponIcons m_Icons;
    private readonly VBoxContainer m_Lines = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly List<(PanelContainer Line, double Age)> m_All = [];

    public HudFeed(WeaponIcons icons)
    {
        m_Icons = icons;
        SetAnchorsPreset(LayoutPreset.TopRight);
        OffsetLeft = -28 - PartWidth;
        OffsetRight = -28;
        OffsetTop = OffsetBottom = 28;
        AddChild(m_Lines);
        m_Lines.SetAnchorsPreset(LayoutPreset.TopWide);
        m_Lines.AddThemeConstantOverride("separation", 6);
    }

    public void Add(KillEntry kill)
    {
        HBoxContainer line = AddLine(kill.Own);
        if (kill.Killer.Length > 0)
        {
            line.AddChild(HudTheme.CreateLabel(18, HudTheme.TeamColor(kill.KillerTeam)));
            line.GetChild<Label>(0).Text = kill.Killer;
        }

        line.AddChild(kill.Weapon is null ? new DrownedIcon() : new FeedIcon(m_Icons, kill.Weapon));
        if (kill.Headshot)
        {
            line.AddChild(new HeadIcon());
        }

        Label victim = HudTheme.CreateLabel(18, HudTheme.TeamColor(kill.VictimTeam));
        victim.Text = kill.Victim;
        line.AddChild(victim);
    }

    public void Add(string text)
    {
        Label label = HudTheme.CreateLabel(18);
        label.Text = text;
        AddLine(false).AddChild(label);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        for (int i = m_All.Count - 1; i >= 0; i--)
        {
            (PanelContainer line, double age) = m_All[i];
            age += delta;
            if (age >= LineSeconds)
            {
                line.QueueFree();
                m_All.RemoveAt(i);
                continue;
            }

            m_All[i] = (line, age);
            line.Modulate = Colors.White with { A = (float)Mathf.Clamp(Mathf.Min(age / AppearSeconds, (LineSeconds - age) / FadeSeconds), 0, 1) };
        }
    }

    private HBoxContainer AddLine(bool own)
    {
        while (m_All.Count >= MostLines)
        {
            m_All[0].Line.QueueFree();
            m_All.RemoveAt(0);
        }

        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ShrinkEnd, MouseFilter = MouseFilterEnum.Ignore, Modulate = Colors.White with { A = 0 } };
        StyleBoxFlat style = HudTheme.Panel(own ? HudTheme.Accent : null);
        (style.ContentMarginLeft, style.ContentMarginRight, style.ContentMarginTop, style.ContentMarginBottom) = (14, 16, 6, 6);
        panel.AddThemeStyleboxOverride("panel", style);
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        line.AddThemeConstantOverride("separation", 12);
        panel.AddChild(line);
        m_Lines.AddChild(panel);
        m_All.Add((panel, 0));
        return line;
    }

    /// <summary>Waits until the silhouette of the weapon is there.</summary>
    private sealed partial class FeedIcon : Control
    {
        private readonly WeaponIcons m_Icons;
        private readonly Weapon m_Weapon;
        private Texture2D? m_Picture;

        public FeedIcon(WeaponIcons icons, Weapon weapon)
        {
            (m_Icons, m_Weapon) = (icons, weapon);
            CustomMinimumSize = new Vector2(74, 24);
            MouseFilter = MouseFilterEnum.Ignore;
            TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        }

        public override void _Process(double delta)
        {
            if (m_Picture is null && m_Icons.Of(m_Weapon) is Texture2D picture)
            {
                m_Picture = picture;
                QueueRedraw();
            }
        }

        public override void _Draw()
        {
            if (m_Picture is not null)
            {
                HudTheme.DrawFitted(this, m_Picture, new Rect2(Vector2.Zero, Size), HudTheme.Text);
            }
        }
    }

    /// <summary>A hand above the waves.</summary>
    private sealed partial class DrownedIcon : Control
    {
        public DrownedIcon()
        {
            CustomMinimumSize = new Vector2(34, 24);
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override void _Draw()
        {
            float middle = Size.X / 2;
            foreach ((float x, float top) in new[] { (-4.5f, 4f), (-1.5f, 1.5f), (1.5f, 2f), (4.5f, 4.5f) })
            {
                DrawLine(new Vector2(middle + x, 10), new Vector2(middle + (x * 1.15f), top), HudTheme.Text, 2.2f, true);
            }

            DrawColoredPolygon([new Vector2(middle - 5.6f, 8), new Vector2(middle + 5.6f, 8), new Vector2(middle + 4, 15), new Vector2(middle - 4, 15)], HudTheme.Text);
            DrawLine(new Vector2(middle - 4.5f, 13), new Vector2(middle - 9, 8), HudTheme.Text, 2.2f, true);
            for (int wave = 0; wave < 2; wave++)
            {
                var line = new Vector2[21];
                for (int i = 0; i < line.Length; i++)
                {
                    line[i] = new Vector2(middle - 15 + (i * 1.5f), 17 + (wave * 4.5f) + (Mathf.Sin(i * Mathf.Pi / 4) * 1.6f));
                }

                DrawPolyline(line, new Color(0.45f, 0.83f, 0.96f), 2, true);
            }
        }
    }

    private sealed partial class HeadIcon : Control
    {
        public HeadIcon()
        {
            CustomMinimumSize = new Vector2(20, 24);
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override void _Draw()
        {
            Vector2 middle = Size / 2;
            DrawArc(middle, 7, 0, Mathf.Tau, 24, HudTheme.Accent, 2, true);
            DrawCircle(middle, 2.5f, HudTheme.Accent);
        }
    }
}
