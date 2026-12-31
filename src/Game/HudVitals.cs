using System;
using Godot;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Health, armor and helmet.</summary>
public sealed partial class HudVitals : HudPart
{
    private const float LowShare = 0.5f;

    /// <summary>From here on the display warns.</summary>
    public const float CriticalShare = 0.25f;

    /// <summary>From the lower border of the picture up to this height nothing else may be drawn on the left side.</summary>
    public const float Reserved = 28 + 104 + 12;

    private const int Blocks = 20;
    private const float BlocksStart = 146;
    private const float BlocksEnd = 350;
    private static readonly Vector2 m_PartSize = new(372, 104);

    private readonly Label m_Health;
    private readonly Label m_Armor;
    private float m_Share = 1;
    private float m_Lost = 1;
    private float m_ArmorShare;
    private bool m_Helmet;
    private float m_Left = BlocksStart;

    public HudVitals()
    {
        Place(LayoutPreset.BottomLeft, new Vector2(28, -28 - m_PartSize.Y), m_PartSize);
        m_Health = AddText(42, 56, 4, color: Colors.White);
        m_Armor = AddText(24, 56, 62, color: Colors.White);
    }

    public void Show(in OwnStatus own, int maxHealth, double delta)
    {
        m_Share = Math.Clamp(own.Health / (float)Math.Max(1, maxHealth), 0, 1);
        m_Lost = m_Lost <= m_Share ? m_Share : Approach(m_Lost, m_Share, 3.5f, delta);
        m_ArmorShare = Math.Clamp(own.Armor / (float)Core.Protection.FullArmor, 0, 1);
        m_Helmet = own.Helmet;
        Set(m_Health, $"{Math.Max(0, own.Health)}", ColorOf(m_Share));
        // Modes with a lot of health need more room for the number.
        m_Left = Math.Clamp(m_Health.Position.X + m_Health.GetMinimumSize().X + 12, BlocksStart, BlocksEnd - 80);
        Set(m_Armor, $"{own.Armor}", own.Armor > 0 ? HudTheme.Armor : HudTheme.Dim);
        Redraw((m_Share, m_Lost, m_ArmorShare, m_Helmet, m_Left));
    }

    private static Color ColorOf(float share) => share <= CriticalShare ? HudTheme.Critical : share <= LowShare ? HudTheme.Low : HudTheme.Text;

    public override void _Draw()
    {
        DrawStyleBox(HudTheme.Panel(), new Rect2(Vector2.Zero, m_PartSize));
        DrawRect(new Rect2(0, 0, 3, 26), HudTheme.Accent);
        Color health = ColorOf(m_Share);
        DrawRect(new Rect2(27, 19, 8, 26), health);
        DrawRect(new Rect2(18, 28, 26, 8), health);
        HudTheme.DrawBlocks(this, new Rect2(m_Left, 23, BlocksEnd - m_Left, 18), Blocks, m_Share, health, m_Lost);

        Color armor = m_ArmorShare > 0 ? HudTheme.Armor : HudTheme.Dim with { A = 0.5f };
        DrawColoredPolygon([new Vector2(31, 66), new Vector2(42, 70), new Vector2(41, 82), new Vector2(31, 91), new Vector2(21, 82), new Vector2(20, 70)], armor);
        HudTheme.DrawBlocks(this, new Rect2(146, 74, 170, 8), Blocks, m_ArmorShare, HudTheme.Armor);
        if (m_Helmet)
        {
            // Upper half of a circle with a brim.
            Vector2 middle = new(337, 82);
            var dome = new Vector2[13];
            for (int i = 0; i < dome.Length; i++)
            {
                dome[i] = middle + (Vector2.Left.Rotated(Mathf.Pi * i / (dome.Length - 1)) * 11);
            }

            DrawColoredPolygon(dome, HudTheme.Armor);
            DrawRect(new Rect2(middle.X - 14, middle.Y + 1, 28, 3), HudTheme.Armor);
        }
    }
}
