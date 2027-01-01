using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>What a menu shows next to its list for the entry below the mouse.</summary>
/// <param name="Key">Tells two previews apart. The picture stays as long as it is the same.</param>
public sealed record MenuPreview(string Key, string Title)
{
    public string Text { get; init; } = "";

    /// <summary>Below the title, for example what is played where.</summary>
    public string Subtitle { get; init; } = "";

    /// <summary>What the host of this match has set.</summary>
    public IReadOnlyList<MatchFact> Rules { get; init; } = [];

    /// <summary>Why the entry cannot be chosen.</summary>
    public string Warning { get; init; } = "";

    /// <summary>A photo.</summary>
    public Func<Texture2D?>? Picture { get; init; }

    /// <summary>What a card shows instead of a picture, see <see cref="ModeSymbol"/>.</summary>
    public string? Symbol { get; init; }

    /// <summary>A map from above.</summary>
    public GameMap? Map { get; init; }

    /// <summary>Creates a model that is shown from all sides.</summary>
    public Func<Node3D?>? Model { get; init; }

    public IReadOnlyList<WeaponFact> Facts { get; init; } = [];

    /// <summary>Shows how the display looks with these settings.</summary>
    public UserSettings? Display { get; init; }
}

/// <summary>The plate on the right side of a menu.</summary>
public sealed partial class MenuPane : PanelContainer
{
    private const float PictureHeight = 270;

    /// <summary>With many lines below it.</summary>
    private const float LowPictureHeight = 200;

    /// <summary>With two columns of rules.</summary>
    private const float WideWidth = 800;

    /// <summary>More than these get a second column.</summary>
    private const int RulesInOneColumn = 7;

    private const int ColumnGap = 28;

    private readonly VBoxContainer m_Column = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly float m_NormalWidth;
    private string m_Shown = "";

    public MenuPane(float width = 620)
    {
        m_NormalWidth = PaneWidth = width;
        // A click on it is not a click next to the menu.
        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = new Vector2(PaneWidth, 0);
        m_Column.AddThemeConstantOverride("separation", 10);
        AddChild(m_Column);
    }

    public float PaneWidth { get; private set; }

    private float TextWidth => PaneWidth - 48;

    /// <summary>All texts, so that changes are noticed.</summary>
    public string ShownText => m_Shown;

    public void Clear()
    {
        m_Shown = "";
        Visible = false;
        Empty();
    }

    /// <summary>How wide it gets for this preview. It stays narrow where there is no room for more.</summary>
    public float WidthFor(MenuPreview preview, float room) => preview.Rules.Count > RulesInOneColumn && room >= WideWidth ? Mathf.Max(WideWidth, m_NormalWidth) : m_NormalWidth;

    public void Show(MenuPreview preview, float room = 0)
    {
        float width = WidthFor(preview, room);
        Visible = true;
        // Prices, reasons and settings can change while the same entry is shown.
        string shown = $"{width}|{preview.Key}|{preview.Title}|{preview.Text}|{preview.Warning}|{preview.Subtitle}|{string.Join(';', preview.Rules)}|{(preview.Display is null ? "" : DisplaySample.Describe(preview.Display))}";
        if (shown == m_Shown)
        {
            return;
        }

        m_Shown = shown;
        Empty();
        PaneWidth = width;
        CustomMinimumSize = new Vector2(width, 0);
        AddThemeStyleboxOverride("panel", HudTheme.Panel(HudTheme.Accent, Mathf.Max(HudTheme.Opacity, 0.82f), 24));
        AddText(preview.Title, 26, HudTheme.Accent);
        AddText(preview.Subtitle, 22, HudTheme.Text);
        Control? picture = preview.Map is GameMap map ? new MapPlanView(map) : preview.Model is not null ? new ModelView(preview.Model) : preview.Display is not null ? new DisplaySample(preview.Display) : null;
        float height = preview.Rules.Count > 0 ? LowPictureHeight : PictureHeight;
        if (preview.Picture?.Invoke() is Texture2D photo)
        {
            m_Column.AddChild(new TextureRect
            {
                Texture = photo, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                CustomMinimumSize = new Vector2(TextWidth, height), MouseFilter = MouseFilterEnum.Ignore,
            });
        }

        if (picture is not null)
        {
            picture.CustomMinimumSize = new Vector2(TextWidth, height);
            m_Column.AddChild(picture);
        }

        foreach (WeaponFact fact in preview.Facts)
        {
            AddFact(fact);
        }

        AddText(preview.Text, 19, HudTheme.Text);
        AddRules(preview.Rules);
        AddText(preview.Warning, 21, HudTheme.Critical);
        ResetSize();
    }

    private void Empty()
    {
        foreach (Node child in m_Column.GetChildren())
        {
            m_Column.RemoveChild(child);
            child.QueueFree();
        }
    }

    private void AddText(string text, int size, Color color)
    {
        if (text.Length == 0)
        {
            return;
        }

        Label label = HudTheme.CreateLabel(size, color);
        label.Text = text;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.CustomMinimumSize = new Vector2(TextWidth, 0);
        m_Column.AddChild(label);
    }

    private void AddRules(IReadOnlyList<MatchFact> rules)
    {
        if (rules.Count == 0)
        {
            return;
        }

        int columns = PaneWidth >= WideWidth && rules.Count > RulesInOneColumn ? 2 : 1;
        var sides = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        sides.AddThemeConstantOverride("separation", ColumnGap);
        foreach (MatchFact[] part in rules.Chunk((rules.Count + columns - 1) / columns))
        {
            var lines = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2((TextWidth - (ColumnGap * (columns - 1))) / columns, 0) };
            lines.AddThemeConstantOverride("separation", 1);
            foreach (MatchFact rule in part)
            {
                lines.AddChild(CreateRule(rule));
            }

            sides.AddChild(lines);
        }

        m_Column.AddChild(sides);
    }

    private static HBoxContainer CreateRule(MatchFact rule)
    {
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        Label name = HudTheme.CreateLabel(18, HudTheme.Dim);
        name.Text = rule.Name;
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Label value = HudTheme.CreateLabel(18, rule.Changed ? HudTheme.Accent : HudTheme.Text);
        value.Text = rule.Value;
        line.AddChild(name);
        line.AddChild(value);
        return line;
    }

    private void AddFact(WeaponFact fact)
    {
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        line.AddThemeConstantOverride("separation", 12);
        Label name = HudTheme.CreateLabel(18, HudTheme.Dim);
        name.Text = Loca.Text(fact.Key);
        name.CustomMinimumSize = new Vector2(180, 0);
        Label value = HudTheme.CreateLabel(18);
        value.Text = fact.Value;
        value.CustomMinimumSize = new Vector2(90, 0);
        value.HorizontalAlignment = HorizontalAlignment.Right;
        line.AddChild(name);
        line.AddChild(new FactBar(fact.Share) { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        line.AddChild(value);
        m_Column.AddChild(line);
    }

    private sealed partial class FactBar(float share) : Control
    {
        public override void _Draw() => HudTheme.DrawBlocks(this, new Rect2(0, (Size.Y - 12) / 2, Size.X, 12), 20, share, HudTheme.Accent);
    }
}

/// <summary>A model on a small stage of its own that slowly turns. It is only drawn while the menu is open.</summary>
public sealed partial class ModelView : SubViewportContainer
{
    private const float TurnSpeed = 0.55f;
    private const float WidestTurn = 0.75f;
    private const float CameraFov = 28;

    private readonly SubViewport m_Stage = new() { OwnWorld3D = true, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible };
    private readonly Node3D m_Pivot = new();
    private readonly Camera3D m_Camera = new() { Fov = CameraFov, Near = 0.02f, Far = 30 };
    private double m_Time;

    public ModelView(Func<Node3D?> create)
    {
        Stretch = true;
        MouseFilter = MouseFilterEnum.Ignore;
        // Already here: the container only gives its size to stages that it has when it gets its own.
        AddChild(m_Stage);
        m_Stage.AddChild(m_Pivot);
        m_Stage.AddChild(m_Camera);
        m_Stage.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.ClearColor,
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.72f, 0.78f, 0.86f),
                AmbientLightEnergy = 0.7f,
            },
        });
        m_Stage.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-42, 60, 0), LightEnergy = 1.5f });
        m_Stage.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-12, -150, 0), LightEnergy = 0.8f, LightColor = new Color(0.7f, 0.82f, 1) });
        if (create() is not Node3D model)
        {
            return;
        }

        m_Pivot.AddChild(model);
        Godot.Aabb bounds = WeaponIcons.BoundsOf(model);
        model.Position -= bounds.GetCenter();
        // The barrel points to the right, like on the silhouettes.
        float half = Mathf.Tan(Mathf.DegToRad(CameraFov) / 2);
        float distance = Mathf.Max(bounds.Size.Y / 2 / half, bounds.Size.Z / 2 / (half * 1.6f)) + (bounds.Size.X / 2);
        m_Camera.Position = new Vector3(Mathf.Max(0.1f, distance) * 1.2f, 0, 0);
        m_Camera.RotationDegrees = new Vector3(0, 90, 0);
        m_Pivot.Rotation = PoseAt(0);
    }

    public override void _EnterTree() => WorldView.Smooth(m_Stage, GetViewport());

    public override void _Process(double delta)
    {
        if (IsVisibleInTree())
        {
            m_Time += delta;
            m_Pivot.Rotation = PoseAt(m_Time);
        }
    }

    private static Vector3 PoseAt(double time) => new(0, 0.35f + (Mathf.Sin((float)time * TurnSpeed) * WidestTurn), 0.12f);
}

/// <summary>Crosshair, colors and plates as they will look in the game, in front of a dark and a bright wall.</summary>
public sealed partial class DisplaySample : Control
{
    private readonly UserSettings m_Settings;

    public DisplaySample(UserSettings settings)
    {
        m_Settings = settings;
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
    }

    public static string Describe(UserSettings settings) => string.Join(
        '|', settings.HudScale, settings.HudOpacity, settings.HudAccent, settings.HudPalette, settings.HudContrast, settings.HudRedEdge,
        settings.CrosshairColor, settings.CrosshairThickness, settings.CrosshairLength, settings.CrosshairGap, settings.CrosshairOutline, settings.CrosshairDot);

    public override void _Draw()
    {
        float half = Size.X / 2;
        DrawRect(new Rect2(0, 0, half, Size.Y), new Color(0.2f, 0.23f, 0.24f));
        DrawRect(new Rect2(half, 0, half, Size.Y), new Color(0.78f, 0.74f, 0.66f));
        HudCenter.DrawCrosshair(this, new Vector2(half / 2, 90), m_Settings, 0);
        HudCenter.DrawCrosshair(this, new Vector2(half * 1.5f, 90), m_Settings, 0);

        float edge = 26 * m_Settings.HudRedEdge;
        for (int i = 0; i < 6 && edge > 0; i++)
        {
            var color = new Color(0.8f, 0.05f, 0.04f, 0.11f);
            float width = edge * (6 - i) / 6;
            DrawRect(new Rect2(0, 0, width, Size.Y), color);
            DrawRect(new Rect2(Size.X - width, 0, width, Size.Y), color);
        }

        float scale = m_Settings.HudScale;
        DrawSetTransform(new Vector2(half, Size.Y - 14), 0, Vector2.One * scale);
        var plate = new Rect2(-180, -104, 360, 104);
        DrawStyleBox(HudTheme.Panel(), plate);
        DrawRect(new Rect2(plate.Position, new Vector2(3, 26)), HudTheme.Accent);
        DrawSample(-90, HudTheme.TeamColor(1), "team.blue", 0.8f);
        DrawSample(-66, HudTheme.TeamColor(2), "team.red", 0.6f);
        DrawSample(-42, HudTheme.Low, "hud.sample_low", 0.4f);
        DrawSample(-18, HudTheme.Critical, "hud.sample_critical", 0.2f);
        DrawSetTransform(Vector2.Zero);
    }

    private void DrawSample(float y, Color color, string key, float share)
    {
        DrawString(HudTheme.Font, new Vector2(-164, y + 6), Loca.Text(key), HorizontalAlignment.Left, 150, 16, HudTheme.Text);
        HudTheme.DrawBlocks(this, new Rect2(0, y - 6, 160, 12), 15, share, color);
    }
}
