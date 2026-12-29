using System;
using Godot;

namespace SubnetZero.Game;

/// <summary>Frame around the replay of a kill: who it was, with which weapon, from how far away and with how much health left.</summary>
public sealed partial class HudReplay : HudPart
{
    private const float Bar = 92;
    private const float CardWidth = 760;
    private const float CardHeight = 104;

    private readonly WeaponIcons m_Icons;
    private readonly Label m_Title;
    private readonly Label m_Name;
    private readonly Label m_Facts;
    private readonly Label m_Skip;
    private ReplayState? m_State;

    public HudReplay(WeaponIcons icons)
    {
        m_Icons = icons;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        m_Title = AddText(32, 0, 0, HorizontalAlignment.Center, Colors.White);
        m_Name = AddText(30, 0, 0, color: Colors.White);
        m_Facts = AddText(19, 0, 0, color: HudTheme.Dim);
        m_Skip = AddText(18, 0, 0, HorizontalAlignment.Center, HudTheme.Dim);
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public void Show(ReplayState? state)
    {
        Shown = state is not null;
        if (state is null)
        {
            return;
        }

        m_State = state;
        var card = new Vector2((Size.X - CardWidth) / 2, Size.Y - Bar - CardHeight - 24);
        Move(m_Title, new Vector2(Size.X / 2, 25));
        Move(m_Name, card + new Vector2(28, 14));
        Move(m_Facts, card + new Vector2(28, 60));
        Move(m_Skip, new Vector2(Size.X / 2, Size.Y - 58));
        Set(m_Title, Loca.Text(state.Final ? "replay.final" : "replay.title"), HudTheme.Accent);
        Set(m_Name, state.Killer, state.Team == 0 ? HudTheme.Text : WorldView.TeamColor(state.Team).Lightened(0.35f));
        string weapon = state.Weapon is null ? "" : $"{Loca.Text(state.Weapon.NameKey)}   ";
        m_Facts.Text = $"{weapon}{Loca.Text("replay.distance", MathF.Round(state.Distance))}   {Loca.Text("replay.health", state.Health)}";
        m_Skip.Text = Loca.Text("replay.skip");
        Redraw((Size, state, state.Weapon is null ? null : m_Icons.Of(state.Weapon)));
    }

    public override void _Draw()
    {
        if (m_State is null)
        {
            return;
        }

        var dark = new Color(0.02f, 0.03f, 0.04f, 0.88f);
        DrawRect(new Rect2(0, 0, Size.X, Bar), dark);
        DrawRect(new Rect2(0, Size.Y - Bar, Size.X, Bar), dark);
        DrawRect(new Rect2(0, Bar, Size.X, 2), HudTheme.Accent with { A = 0.6f });
        DrawRect(new Rect2(0, Size.Y - Bar - 2, Size.X, 2), HudTheme.Accent with { A = 0.6f });
        var card = new Rect2((Size.X - CardWidth) / 2, Size.Y - Bar - CardHeight - 24, CardWidth, CardHeight);
        DrawStyleBox(HudTheme.Panel(), card);
        DrawRect(new Rect2(card.Position, new Vector2(4, CardHeight)), HudTheme.Accent);
        if (m_State.Weapon is not null && m_Icons.Of(m_State.Weapon) is Texture2D icon)
        {
            HudTheme.DrawFitted(this, icon, new Rect2(card.End.X - 280, card.Position.Y + 14, 256, CardHeight - 28), HudTheme.Text);
        }
    }

    private static void Move(Label label, Vector2 place)
    {
        label.OffsetLeft = label.OffsetRight = place.X;
        label.OffsetTop = label.OffsetBottom = place.Y;
    }
}
