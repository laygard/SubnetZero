using System;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>The large words for kills in a row. They jump in, stay for a moment and fade.</summary>
public sealed partial class HudStreak : HudPart
{
    private const double Seconds = 2.2;
    private const double FadeSeconds = 0.5;
    private const double JumpSeconds = 0.16;
    private const int LetterSize = 54;
    private static readonly Vector2 m_PartSize = new(900, 76);

    private readonly Label m_Text;
    private double m_Age = Seconds;

    public HudStreak()
    {
        // Above the crosshair and below everything that the mode shows at the top.
        Place(LayoutPreset.CenterTop, new Vector2(-m_PartSize.X / 2, 268), m_PartSize);
        PivotOffset = m_PartSize / 2;
        m_Text = AddText(LetterSize, m_PartSize.X / 2, 0, HorizontalAlignment.Center, Colors.White, outline: true);
    }

    public void Show(StreakCall call)
    {
        // The more kills, the hotter.
        int step = KillStreaks.IsChain(call) ? (int)call : (int)call - (int)StreakCall.KillingSpree;
        int last = KillStreaks.IsChain(call) ? (int)StreakCall.MonsterKill : (int)StreakCall.Godlike - (int)StreakCall.KillingSpree;
        Set(m_Text, StreakAnnouncer.TextOf(call), HudTheme.Accent.Lerp(HudTheme.Critical, step / (float)last));
        m_Age = 0;
    }

    public override void _Process(double delta)
    {
        m_Age = Math.Min(m_Age + delta, Seconds);
        float opacity = Shown ? (float)Math.Clamp((Seconds - m_Age) / FadeSeconds, 0, 1) : 0;
        Visible = opacity > 0;
        Modulate = Colors.White with { A = opacity };
        Scale = Vector2.One * Mathf.Lerp(1.6f, 1, (float)Mathf.SmoothStep(0, JumpSeconds, m_Age));
    }
}
