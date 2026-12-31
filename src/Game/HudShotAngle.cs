using System;
using Godot;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>The victim of a replay from above, looking up, with a colored line for the shot.</summary>
public sealed partial class HudShotAngle : HudPart
{
    public const float Width = 360;

    /// <summary>Less than this is level ground.</summary>
    private const float LevelDegrees = 4;
    private const float Ring = 44;

    private static readonly string[] m_Sides =
    [
        "killcam.from_front", "killcam.from_front_right", "killcam.from_right", "killcam.from_back_right",
        "killcam.from_back", "killcam.from_back_left", "killcam.from_left", "killcam.from_front_left",
    ];

    private readonly Label m_Title;
    private readonly Label m_Side;
    private readonly Label m_Rise;
    private KillShot m_Shot;

    public HudShotAngle()
    {
        m_Title = Text(18, HudTheme.Dim);
        m_Side = Text(22, HudTheme.Text);
        m_Rise = Text(18, HudTheme.Text);
    }

    public void Show(in KillShot shot)
    {
        m_Shot = shot;
        float degrees = Mathf.RadToDeg(shot.Rise);
        m_Title.Text = Loca.Text("killcam.angle");
        m_Side.Text = Loca.Text(shot.Side is float side ? m_Sides[Mathf.PosMod(Mathf.RoundToInt(side / (Mathf.Pi / 4)), 8)] : degrees > 0 ? "killcam.from_above" : "killcam.from_below");
        m_Rise.Text = MathF.Abs(degrees) < LevelDegrees ? Loca.Text("killcam.level") : Loca.Text(degrees > 0 ? "killcam.above" : "killcam.below", MathF.Round(MathF.Abs(degrees)));
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        Stack(122, 0, Size.Y, m_Title, m_Side, m_Rise);
    }

    public override void _Draw()
    {
        DrawStyleBox(HudTheme.Panel(HudTheme.Critical), new Rect2(Vector2.Zero, Size));
        var middle = new Vector2(62, Size.Y / 2);
        DrawArc(middle, Ring, 0, Mathf.Tau, 48, HudTheme.Empty, 2, antialiased: true);
        // What the victim could see.
        DrawColoredPolygon([middle, middle + (Up(-0.62f) * Ring), middle + (Up(-0.3f) * Ring), middle + (Up(0) * Ring), middle + (Up(0.3f) * Ring), middle + (Up(0.62f) * Ring)], HudTheme.Empty);
        DrawSetTransform(middle, 0, new Vector2(1, 0.5f));
        DrawCircle(Vector2.Zero, 15, HudTheme.Dim, antialiased: true);
        DrawSetTransform(Vector2.Zero);
        DrawCircle(middle, 7.5f, HudTheme.Text, antialiased: true);
        if (m_Shot.Side is not float side)
        {
            DrawCircle(middle, 5, HudTheme.Critical, antialiased: true);
            return;
        }

        Vector2 way = Up(side);
        Vector2 across = way.Orthogonal();
        Vector2 tip = middle + (way * 9);
        DrawArc(middle, Ring, side - (Mathf.Pi / 2) - 0.3f, side - (Mathf.Pi / 2) + 0.3f, 12, HudTheme.Critical, 5, antialiased: true);
        DrawLine(middle + (way * Ring), tip + (way * 9), HudTheme.Critical, 4, antialiased: true);
        DrawColoredPolygon([tip, tip + (way * 13) + (across * 8), tip + (way * 13) - (across * 8)], HudTheme.Critical);
    }

    /// <param name="angle">Clockwise from straight up.</param>
    private static Vector2 Up(float angle) => new(Mathf.Sin(angle), -Mathf.Cos(angle));

    private Label Text(int size, Color color)
    {
        Label label = HudTheme.CreateLabel(size, null, outline: true);
        label.SelfModulate = color;
        AddChild(label);
        return label;
    }
}
