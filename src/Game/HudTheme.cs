using System;
using Godot;

namespace SubnetZero.Game;

/// <summary>Colors, font and panels of everything on the screen. Follows the settings of the player.</summary>
public static class HudTheme
{
    /// <summary>Accent colors to choose from. The last choice after them is the color of the own team.</summary>
    public static readonly (string Key, Color Color)[] Accents =
    [
        ("color.amber", Color.FromHtml("ffb43a")),
        ("color.cyan", Color.FromHtml("3fd8e8")),
        ("color.lime", Color.FromHtml("a6e34b")),
        ("color.orange", Color.FromHtml("ff8a3d")),
        ("color.violet", Color.FromHtml("b79bff")),
    ];

    public static readonly (string Key, Color Color)[] CrosshairColors =
    [
        ("color.green", Color.FromHtml("8cff8c")),
        ("color.white", Colors.White),
        ("color.cyan", Color.FromHtml("4df2ff")),
        ("color.yellow", Color.FromHtml("fff04d")),
        ("color.magenta", Color.FromHtml("ff5cf0")),
        ("color.red", Color.FromHtml("ff4a3d")),
    ];

    public static readonly string[] Palettes = ["palette.standard", "palette.red_green", "palette.blue_yellow"];

    // Blue team, red team, little left, almost nothing left. For weak red and green the pairs differ in brightness and in blue.
    private static readonly Color[][] m_Palettes =
    [
        [Color.FromHtml("5b9bff"), Color.FromHtml("ff6b57"), Color.FromHtml("ff9a3c"), Color.FromHtml("ff5a4a")],
        [Color.FromHtml("56b4e9"), Color.FromHtml("f07f1c"), Color.FromHtml("f0e442"), Color.FromHtml("f07f1c")],
        [Color.FromHtml("2fd0c8"), Color.FromHtml("ff5c8a"), Color.FromHtml("ffa3b8"), Color.FromHtml("ff3d5e")],
    ];

    private const int CutCorner = 12;

    private static int m_Accent;
    private static int m_Palette;
    private static byte m_Team;

    /// <summary>Narrow and heavy, because thin letters disappear in front of a bright wall.</summary>
    public static Font Font { get; } = new SystemFont
    {
        FontNames = ["Bahnschrift", "DejaVu Sans Condensed", "Roboto Condensed", "Liberation Sans Narrow", "Arial", "sans-serif"],
        FontWeight = 700,
        AllowSystemFallback = true,
    };

    public static bool Contrast { get; private set; }
    public static float Opacity { get; private set; } = 0.76f;

    public static Color Text => Contrast ? Colors.White : Color.FromHtml("eef3f5");
    public static Color Dim => Contrast ? Color.FromHtml("d9e0e4") : Color.FromHtml("a3afb6");
    public static Color Accent => m_Accent < Accents.Length ? Accents[m_Accent].Color : m_Team == 0 ? Accents[0].Color : TeamColor(m_Team);
    public static Color Low => m_Palettes[m_Palette][2];
    public static Color Critical => m_Palettes[m_Palette][3];
    public static Color Armor => Color.FromHtml("c9d3d9");
    public static Color Empty => new(1, 1, 1, Contrast ? 0.28f : 0.14f);

    public static Color TeamColor(byte team) => team switch { 1 => m_Palettes[m_Palette][0], 2 => m_Palettes[m_Palette][1], _ => Text };

    /// <summary>Color from a script. "team_1" and "team_2" follow the choice of the player.</summary>
    public static Color MarkerColor(string color) => color switch { "team_1" => TeamColor(1), "team_2" => TeamColor(2), _ => Color.FromString(color, Colors.White) };

    public static void Apply(UserSettings settings)
    {
        m_Accent = Math.Clamp(settings.HudAccent, 0, Accents.Length);
        m_Palette = Math.Clamp(settings.HudPalette, 0, m_Palettes.Length - 1);
        Contrast = settings.HudContrast;
        Opacity = Contrast ? Mathf.Max(settings.HudOpacity, 0.92f) : settings.HudOpacity;
    }

    /// <summary>Only needed for the accent in the color of the team. Returns true if something looks different now.</summary>
    public static bool UseTeam(byte team)
    {
        bool changed = m_Team != team && m_Accent >= Accents.Length;
        m_Team = team;
        return changed;
    }

    /// <summary>Matte dark plate with one cut corner.</summary>
    /// <param name="line">Color of a line on the left, or null.</param>
    public static StyleBoxFlat Panel(Color? line = null, float? opacity = null, int margin = 0)
    {
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.047f, 0.063f, 0.075f, opacity ?? Opacity),
            CornerRadiusBottomRight = CutCorner,
            // One step instead of a curve: a straight cut.
            CornerDetail = 1,
        };
        style.SetContentMarginAll(margin);
        if (Contrast)
        {
            style.SetBorderWidthAll(1);
            style.BorderColor = new Color(1, 1, 1, 0.55f);
        }

        if (line is Color color)
        {
            style.SetBorderWidthAll(0);
            style.BorderWidthLeft = 3;
            style.BorderColor = color;
        }

        return style;
    }

    public static Label CreateLabel(int size, Color? color = null, bool outline = false)
    {
        var label = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontOverride("font", Font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? Text);
        if (outline)
        {
            // For texts without a plate behind them.
            label.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
            label.AddThemeConstantOverride("outline_size", 6);
        }

        return label;
    }

    /// <summary>A bar of single blocks, like the lights of a network port.</summary>
    /// <param name="lost">Share that has just been lost and is still shown for a moment.</param>
    public static void DrawBlocks(CanvasItem canvas, Rect2 area, int count, float share, Color color, float lost = 0, float gap = 3)
    {
        float width = (area.Size.X - (gap * (count - 1))) / count;
        int filled = share <= 0 ? 0 : Math.Clamp(Mathf.CeilToInt((share * count) - 0.001f), 1, count);
        int before = Math.Clamp(Mathf.CeilToInt((lost * count) - 0.001f), 0, count);
        for (int i = 0; i < count; i++)
        {
            canvas.DrawRect(
                new Rect2(area.Position.X + (i * (width + gap)), area.Position.Y, width, area.Size.Y),
                i < filled ? color : i < before ? Critical with { A = 0.6f } : Empty);
        }
    }

    /// <summary>Draws a picture as large as possible inside an area, without stretching it.</summary>
    public static void DrawFitted(CanvasItem canvas, Texture2D picture, Rect2 area, Color color)
    {
        Vector2 size = picture.GetSize();
        float scale = Mathf.Min(area.Size.X / size.X, area.Size.Y / size.Y);
        canvas.DrawTextureRect(picture, new Rect2(area.Position + ((area.Size - (size * scale)) / 2), size * scale), false, color);
    }
}
