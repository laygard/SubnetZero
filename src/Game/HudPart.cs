using System;
using Godot;

namespace SubnetZero.Game;

/// <summary>One group of the display with a fixed place. Fades in and out and is only drawn again when something has changed.</summary>
public abstract partial class HudPart : Control
{
    private const float FadePerSecond = 7;

    private object? m_Drawn;

    protected HudPart()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Modulate = Colors.White with { A = 0 };
        Visible = false;
    }

    /// <summary>Whether the player should see it. The change takes a moment.</summary>
    public bool Shown { get; set; }

    /// <summary>Gone at once instead of fading.</summary>
    public void Vanish()
    {
        Shown = Visible = false;
        Modulate = Modulate with { A = 0 };
    }

    public override void _Process(double delta)
    {
        float opacity = Mathf.MoveToward(Modulate.A, Shown ? 1 : 0, (float)delta * FadePerSecond);
        if (opacity != Modulate.A)
        {
            Modulate = Modulate with { A = opacity };
        }

        Visible = opacity > 0;
    }

    /// <summary>Fixed distance to one corner or side. The size is always the same.</summary>
    protected void Place(LayoutPreset corner, Vector2 offset, Vector2 size)
    {
        SetAnchorsPreset(corner);
        OffsetLeft = offset.X;
        OffsetTop = offset.Y;
        OffsetRight = offset.X + size.X;
        OffsetBottom = offset.Y + size.Y;
    }

    /// <summary>Draws again if this is not what is on the screen.</summary>
    protected void Redraw(object state)
    {
        if (!Equals(m_Drawn, state))
        {
            m_Drawn = state;
            QueueRedraw();
        }
    }

    /// <summary>A text inside of this part.</summary>
    /// <param name="x">Left border, or the right one for texts aligned to the right, or the middle.</param>
    protected Label AddText(int size, float x, float y, HorizontalAlignment alignment = HorizontalAlignment.Left, Color? color = null, bool outline = false)
    {
        Label label = HudTheme.CreateLabel(size, color, outline);
        AddChild(label);
        label.HorizontalAlignment = alignment;
        label.GrowHorizontal = alignment switch
        {
            HorizontalAlignment.Center => GrowDirection.Both,
            HorizontalAlignment.Right => GrowDirection.Begin,
            _ => GrowDirection.End,
        };
        label.OffsetLeft = label.OffsetRight = x;
        label.OffsetTop = label.OffsetBottom = y;
        return label;
    }

    protected static void Set(Label label, string text, Color color)
    {
        label.Text = text;
        if (label.SelfModulate != color)
        {
            // Labels are created white where this is used, so the color can change without a new theme.
            label.SelfModulate = color;
        }
    }

    /// <summary>
    /// Puts lines of text below each other, in the middle of the given height. Fonts differ from system to system in how high a line is,
    /// so fixed places would let the lines overlap on some of them.
    /// </summary>
    protected static void Stack(float left, float top, float height, params ReadOnlySpan<Label> lines)
    {
        float at = top + ((height - HeightOf(lines)) / 2);
        foreach (Label line in lines)
        {
            line.Position = new Vector2(left, at);
            at += line.GetCombinedMinimumSize().Y;
        }
    }

    protected static float HeightOf(params ReadOnlySpan<Label> lines)
    {
        float height = 0;
        foreach (Label line in lines)
        {
            height += line.GetCombinedMinimumSize().Y;
        }

        return height;
    }

    protected static float Approach(float value, float target, float speed, double delta) =>
        MathF.Abs(target - value) < 0.002f ? target : Mathf.Lerp(value, target, 1 - Mathf.Exp(-speed * (float)delta));
}
