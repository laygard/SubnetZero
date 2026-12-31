using System;
using Godot;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Over a replay: that it is one, whose eyes these are, the weapon, how long it goes on and the key that ends it.</summary>
public sealed partial class HudKillCam : HudPart
{
    private const float Bar = 64;
    private const float PlateWidth = 620;
    private const float PlateHeight = 112;
    private const float PlateBottom = 102;
    private const float Margin = 22;
    private const float Gap = 12;
    private const float PictureWidth = 206;

    private readonly WeaponIcons m_Icons;
    private readonly Label m_Title;
    private readonly Label m_Killer;
    private readonly Label m_Details;
    private readonly Label m_Facts;
    private readonly Label m_Skip;
    private readonly HudShotAngle m_Angle = new();
    private KillCamState m_State;
    private Texture2D? m_Picture;
    private float m_Blink;

    public HudKillCam(WeaponIcons icons)
    {
        m_Icons = icons;
        SetAnchorsPreset(LayoutPreset.FullRect);
        m_Title = Text(30, HudTheme.Text);
        m_Killer = Text(30, Colors.White);
        m_Details = Text(18, HudTheme.Dim);
        m_Facts = Text(18, HudTheme.Text);
        m_Skip = Text(18, HudTheme.Text);
        m_Skip.HorizontalAlignment = HorizontalAlignment.Right;
        AddChild(m_Angle);
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    public void Show(in KillCamState state)
    {
        m_State = state;
        m_Picture = state.Weapon is null ? null : m_Icons.Of(state.Weapon);
        m_Title.Text = Loca.Text(state.Final ? "killcam.final" : "killcam.title");
        Set(m_Killer, state.Killer, state.KillerTeam == 0 ? HudTheme.Accent : HudTheme.TeamColor(state.KillerTeam));
        string weapon = state.Weapon is null ? "" : Loca.Text(state.Weapon.NameKey);
        string how = state.Headshot ? Loca.Text("killcam.headshot", weapon) : weapon;
        m_Details.Text = !state.Final ? how : Loca.Text("killcam.victim", state.Victim) + (how.Length > 0 ? $"  –  {how}" : "");
        string far = Loca.Text("killcam.distance", MathF.Max(1, MathF.Round(state.Distance)));
        m_Facts.Text = state.Health > 0 ? $"{far}   {Loca.Text("killcam.health", state.Health)}" : far;
        m_Skip.Text = Loca.Text("killcam.skip");
        m_Angle.Shown = state.Shot is not null;
        if (state.Shot is KillShot shot)
        {
            m_Angle.Show(shot);
        }

        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        m_Blink = (m_Blink + (float)delta) % 1;
        Vector2 size = Size;
        m_Title.Position = new Vector2((size.X - m_Title.Size.X) / 2, (Bar - m_Title.Size.Y) / 2);
        m_Skip.Position = new Vector2(size.X - m_Skip.Size.X - 32, size.Y - ((Bar + m_Skip.Size.Y) / 2));
        Rect2 plate = PlateIn(size);
        Stack(plate.Position.X + Margin, plate.Position.Y, plate.Size.Y, m_Killer, m_Details, m_Facts);
        (m_Angle.Position, m_Angle.Size) = (new Vector2(plate.End.X + Gap, plate.Position.Y), new Vector2(HudShotAngle.Width, plate.Size.Y));
    }

    public override void _Draw()
    {
        Vector2 size = Size;
        // Narrow bars like in a film, so nobody takes it for the game itself.
        var dark = new Color(0.02f, 0.025f, 0.03f, 0.86f);
        DrawRect(new Rect2(0, 0, size.X, Bar), dark);
        DrawRect(new Rect2(0, size.Y - Bar, size.X, Bar), dark);
        var line = new Rect2(0, size.Y - Bar, size.X, 3);
        DrawRect(line, HudTheme.Empty);
        DrawRect(line with { Size = new Vector2(size.X * m_State.Progress, 3) }, HudTheme.Critical);
        if (m_Blink < 0.6f)
        {
            DrawCircle(new Vector2(m_Title.Position.X - 24, Bar / 2), 8, HudTheme.Critical, antialiased: true);
        }

        Rect2 plate = PlateIn(size);
        DrawStyleBox(HudTheme.Panel(m_State.KillerTeam == 0 ? HudTheme.Accent : HudTheme.TeamColor(m_State.KillerTeam)), plate);
        if (m_Picture is not null)
        {
            HudTheme.DrawFitted(this, m_Picture, new Rect2(plate.End.X - PictureWidth - 26, plate.Position.Y + 14, PictureWidth, plate.Size.Y - 28), HudTheme.Text);
        }
    }

    /// <summary>The plate grows with its text, so a long name neither runs into the picture of the weapon nor out of the plate.</summary>
    private Rect2 PlateIn(Vector2 size)
    {
        float text = MathF.Max(m_Killer.GetCombinedMinimumSize().X, MathF.Max(m_Details.GetCombinedMinimumSize().X, m_Facts.GetCombinedMinimumSize().X));
        float width = MathF.Max(PlateWidth, Margin + text + Margin + (m_Picture is null ? 0 : PictureWidth + 26));
        float height = MathF.Max(PlateHeight, HeightOf(m_Killer, m_Details, m_Facts) + 16);
        float right = size.X - Gap - (m_Angle.Shown ? Gap + HudShotAngle.Width : 0);
        return new Rect2(MathF.Max(Gap, MathF.Min((size.X - width) / 2, right - width)), size.Y - PlateBottom - height, width, height);
    }

    private Label Text(int size, Color color)
    {
        Label label = HudTheme.CreateLabel(size, null, outline: true);
        label.SelfModulate = color;
        AddChild(label);
        return label;
    }
}
