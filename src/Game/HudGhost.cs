using Godot;

namespace SubnetZero.Game;

/// <summary>All that is left of the display while the player is dead: who is watched, the keys and when it goes on.</summary>
public sealed partial class HudGhost : HudPart
{
    private const float Middle = 340;

    private readonly Label m_Name;
    private readonly Label m_Keys;
    private readonly Label m_Wait;
    private float m_Width;

    public HudGhost()
    {
        Place(LayoutPreset.CenterBottom, new Vector2(-Middle, -176), new Vector2(Middle * 2, 148));
        m_Wait = AddText(30, Middle, 0, HorizontalAlignment.Center, HudTheme.Accent, outline: true);
        m_Name = AddText(26, Middle, 57, HorizontalAlignment.Center);
        m_Keys = AddText(16, Middle, 100, HorizontalAlignment.Center, HudTheme.Dim);
    }

    /// <param name="name">Whoever is watched, or empty for the free camera.</param>
    /// <param name="waitSeconds">Until the next life, 0 if there is nothing to count.</param>
    public void Show(string name, bool canSwitch, bool canFly, bool flying, float waitSeconds)
    {
        m_Name.Text = flying ? Loca.Text("ghost.free") : name.Length > 0 ? Loca.Text("ghost.watching", name) : Loca.Text("ghost.nobody");
        string keys = canSwitch ? Loca.Text(flying ? "ghost.keys_follow" : "ghost.keys_switch") : "";
        string fly = canFly && !flying ? Loca.Text("ghost.keys_fly") : "";
        m_Keys.Text = keys.Length > 0 && fly.Length > 0 ? $"{keys}   {fly}" : keys + fly;
        m_Wait.Text = waitSeconds > 0 ? Loca.Text("ghost.respawn", waitSeconds.ToString("0.0")) : "";
        m_Width = Mathf.Max(m_Name.GetMinimumSize().X, m_Keys.GetMinimumSize().X) + 56;
        Redraw(m_Width);
    }

    public override void _Draw()
    {
        DrawStyleBox(HudTheme.Panel(), new Rect2(Middle - (m_Width / 2), 48, m_Width, 84));
        DrawRect(new Rect2(Middle - (m_Width / 2), 48, 3, 26), HudTheme.Accent);
    }
}
