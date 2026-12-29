using System;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Power-ups and curses that are at work, each with the time that is left.</summary>
public sealed partial class HudEffects : HudPart
{
    private const float RowHeight = 34;
    private const float RowGap = 6;
    private const float PartWidth = 372;
    private const float AboveVitals = 148;
    private const float WarnSeconds = 3;

    /// <summary>In the order of <see cref="Effect"/>.</summary>
    private static readonly (string Key, Color Color)[] m_Looks =
    [
        ("effect.overheal", Color.FromHtml("3fe06a")),
        ("effect.armor", Color.FromHtml("6a9bff")),
        ("effect.haste", Color.FromHtml("ffc21f")),
        ("effect.strength", Color.FromHtml("ff7a3f")),
        ("effect.one_shot", Color.FromHtml("cc7bff")),
        ("effect.wild", Color.FromHtml("cc7bff")),
        ("effect.inverted", Color.FromHtml("cc7bff")),
    ];

    /// <summary>The longest time seen since an effect has started, for the length of its bar.</summary>
    private readonly int[] m_Whole = new int[EffectTimers.Count];
    private EffectTimers m_Left;
    private int m_TickRate = 64;

    public HudEffects()
    {
        float height = EffectTimers.Count * (RowHeight + RowGap);
        Place(LayoutPreset.BottomLeft, new Vector2(28, -AboveVitals - height), new Vector2(PartWidth, height));
    }

    public void Show(GameClient client)
    {
        m_Left = client.State.Effects;
        m_TickRate = client.Session.TickRate;
        var seconds = new HashCode();
        for (int i = 0; i < EffectTimers.Count; i++)
        {
            m_Whole[i] = m_Left[i] == 0 ? 0 : Math.Max(m_Whole[i], m_Left[i]);
            // Tenths of a second are fine enough for the bar.
            seconds.Add(m_Left[i] * 10 / m_TickRate);
        }

        Redraw(seconds.ToHashCode());
    }

    public override void _Draw()
    {
        float bottom = Size.Y;
        for (int i = 0; i < EffectTimers.Count; i++)
        {
            if (m_Left[i] == 0)
            {
                continue;
            }

            float seconds = m_Left[i] / (float)m_TickRate;
            (string key, Color color) = m_Looks[i];
            var area = new Rect2(0, bottom - RowHeight, PartWidth, RowHeight);
            bottom -= RowHeight + RowGap;
            DrawStyleBox(HudTheme.Panel(color), area);
            Vector2 middle = area.Position + new Vector2(24, RowHeight / 2);
            // Another shape as well: a curse points down.
            float way = EffectTimers.IsCurse((Effect)i) ? 1 : -1;
            DrawColoredPolygon([middle + new Vector2(0, way * 8), middle + new Vector2(9, way * -6), middle + new Vector2(-9, way * -6)], color);
            DrawString(HudTheme.Font, area.Position + new Vector2(46, 21), Loca.Text(key), HorizontalAlignment.Left, 240, 18, HudTheme.Text);
            DrawString(HudTheme.Font, area.Position + new Vector2(PartWidth - 86, 21), $"{MathF.Ceiling(seconds):0} s", HorizontalAlignment.Right, 70, 18, seconds < WarnSeconds ? HudTheme.Low : HudTheme.Text);
            DrawRect(new Rect2(area.Position + new Vector2(46, RowHeight - 7), new Vector2((PartWidth - 62) * m_Left[i] / Math.Max(1, m_Whole[i]), 3)), color);
        }
    }
}
