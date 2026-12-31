using System;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>How long the breath still lasts. Only there while the head is under water or somebody comes up for air.</summary>
public sealed partial class HudAir : HudPart
{
    private const int Blocks = 24;
    private const float LowShare = 0.3f;
    private static readonly Vector2 m_PartSize = new(320, 40);
    private static readonly Color m_Water = new(0.45f, 0.83f, 0.96f);

    private readonly Label m_Title;
    private float m_Share = 1;
    private double m_Time;

    public HudAir()
    {
        // Right below the warning of the water. Further down it would lie on the own weapon.
        Place(LayoutPreset.CenterTop, new Vector2(-m_PartSize.X / 2, 282), m_PartSize);
        m_Title = AddText(18, 46, 7, color: Colors.White);
    }

    public void Show(float share, double delta)
    {
        m_Time += delta;
        m_Share = share;
        // Without air it blinks.
        Color color = share > LowShare ? m_Water : share > 0 || m_Time % 0.5 < 0.25 ? HudTheme.Critical : HudTheme.Critical with { A = 0.35f };
        Set(m_Title, Loca.Text("hud.air"), color);
        Redraw(((int)(share * 200), color));
    }

    public override void _Draw()
    {
        Color color = m_Title.SelfModulate;
        DrawStyleBox(HudTheme.Panel(color), new Rect2(Vector2.Zero, m_PartSize));
        foreach ((Vector2 place, float radius) in new[] { (new Vector2(19, 25), 7f), (new Vector2(31, 17), 4.5f), (new Vector2(23, 10), 3f) })
        {
            DrawArc(place, radius, 0, Mathf.Tau, 24, color, 2, true);
        }

        HudTheme.DrawBlocks(this, new Rect2(96, 14, m_PartSize.X - 110, 13), Blocks, m_Share, color);
    }
}

/// <summary>Says that the water rises, and in how many seconds.</summary>
public sealed partial class HudFlood : HudPart
{
    private static readonly Vector2 m_PartSize = new(330, 40);

    private readonly Label m_Text;
    private WaterPhase m_Phase;

    public HudFlood()
    {
        Place(LayoutPreset.CenterTop, new Vector2(-m_PartSize.X / 2, 234), m_PartSize);
        m_Text = AddText(20, (m_PartSize.X / 2) + 16, 6, HorizontalAlignment.Center, Colors.White);
    }

    public void Show(WaterPhase phase, float seconds)
    {
        bool shown = phase is WaterPhase.Warning or WaterPhase.Rising;
        Shown = Shown && shown;
        if (!shown)
        {
            // The last picture stays while it fades out.
            return;
        }

        m_Phase = phase;
        Set(m_Text, phase == WaterPhase.Warning ? Loca.Text("hud.water_soon", Math.Ceiling(seconds)) : Loca.Text("hud.water_rises"), ColorOf(phase));
        Redraw(phase);
    }

    private static Color ColorOf(WaterPhase phase) => phase == WaterPhase.Warning ? HudTheme.Critical : HudTheme.Low;

    public override void _Draw()
    {
        Color color = ColorOf(m_Phase);
        DrawStyleBox(HudTheme.Panel(color), new Rect2(Vector2.Zero, m_PartSize));
        // An arrow above two waves.
        DrawColoredPolygon([new Vector2(26, 6), new Vector2(34, 15), new Vector2(18, 15)], color);
        DrawRect(new Rect2(24, 14, 4, 7), color);
        for (int wave = 0; wave < 2; wave++)
        {
            var line = new Vector2[17];
            for (int i = 0; i < line.Length; i++)
            {
                line[i] = new Vector2(13 + (i * 1.65f), 26 + (wave * 6) + (Mathf.Sin(i * Mathf.Pi / 4) * 2));
            }

            DrawPolyline(line, color, 2, true);
        }
    }
}

/// <summary>Without air the picture gets dark from the border inwards, with every beat of the heart a little more.</summary>
public sealed partial class HudBreath : TextureRect
{
    /// <summary>From this share of the breath on it begins.</summary>
    private const float BeginsAt = 0.3f;

    private static readonly GradientTexture2D m_Ring = new()
    {
        Width = 256,
        Height = 144,
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.5f),
        FillTo = new Vector2(1.1f, 0.5f),
        Gradient = new Gradient { Colors = [new Color(0, 0.02f, 0.03f, 0), new Color(0, 0.02f, 0.03f, 0.75f), new Color(0, 0.01f, 0.02f, 1)], Offsets = [0.15f, 0.62f, 0.9f] },
    };

    private float m_Dark;
    private float m_Wanted;
    private double m_Time;

    public HudBreath()
    {
        Texture = m_Ring;
        ExpandMode = ExpandModeEnum.IgnoreSize;
        StretchMode = StretchModeEnum.Scale;
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    /// <param name="air">Share of the breath that is left.</param>
    /// <param name="health">Share of the life that is left.</param>
    public void Show(float air, float health) => m_Wanted = air >= BeginsAt ? 0 : air > 0 ? (BeginsAt - air) / BeginsAt * 0.5f : 0.62f + ((1 - health) * 0.33f);

    public override void _Process(double delta)
    {
        m_Time += delta;
        m_Dark = Mathf.MoveToward(m_Dark, m_Wanted, (float)delta * 1.1f);
        Visible = m_Dark > 0.004f;
        if (Visible)
        {
            float beat = Mathf.Pow(Mathf.Max(0, Mathf.Sin((float)m_Time * 7.5f)), 4) * 0.12f * m_Dark;
            Modulate = Colors.White with { A = Mathf.Min(1, m_Dark + beat) };
        }
    }
}
