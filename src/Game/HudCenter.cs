using System;
using System.Collections.Generic;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>What a hit of the player has done. Each kind has its own shape, not only its own color.</summary>
public enum HitKind
{
    Body,
    Armor,
    Head,
    Kill,
}

/// <summary>Everything around the middle of the screen: crosshair, scope, hit markers, reloading and where hits come from.</summary>
public sealed partial class HudCenter : Control
{
    private const float MarkSeconds = 0.22f;
    private const float KillMarkSeconds = 0.4f;
    private const float ArcSeconds = 1.3f;
    private const float ArcRadius = 205;
    private const float ArcHalfWidth = 0.32f;
    private const float SameDirection = 0.25f;
    private const int MostArcs = 5;
    private const float MostSpreadPixels = 160;

    private static readonly Vector2[] m_Sides = [Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right];
    private static readonly Vector2[] m_Corners = [new(1, 1), new(-1, 1), new(1, -1), new(-1, -1)];

    private readonly UserSettings m_Settings;
    private readonly List<(float Bearing, float Left, float Strength)> m_Arcs = [];
    private float m_Spread;
    private float m_Reload;
    private float m_Yaw;
    private float m_MarkLeft;
    private HitKind m_Mark;
    private bool m_Crosshair;
    private bool m_Scope;
    private bool m_Empty;

    public HudCenter(UserSettings settings)
    {
        m_Settings = settings;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    /// <param name="active">False while the player is dead, looks like an object or the match is over.</param>
    public void Show(GameClient client, in HudView view, bool active)
    {
        m_Yaw = view.Yaw;
        m_Crosshair = active;
        m_Scope = active && client.State.Zoomed && !(client.ActiveWeapon.HasLens && m_Settings.Graphics[GraphicsParts.Scopes] > 0);
        m_Reload = 0;
        if (!active)
        {
            return;
        }

        PlayerState state = client.State;
        Weapon weapon = client.ActiveWeapon;
        // Over the sights the weapon itself shows where the shot goes.
        m_Crosshair = state.AimShare < 0.5f;
        float spread = WeaponHandling.SpreadOf(state, weapon, client.Session.Movement);
        float pixels = Mathf.Tan(spread) / Mathf.Tan(Mathf.DegToRad(view.Fov) / 2) * Size.Y / 2;
        m_Spread = Mathf.Lerp(m_Spread, Mathf.Min(pixels, MostSpreadPixels), 0.35f);
        m_Reload = state.ReloadTicks > 0 && weapon.ReloadSeconds > 0 ? Math.Clamp(1 - (state.ReloadTicks / (float)WeaponHandling.ReloadTicksOf(weapon, state.Active.Magazine, client.Session.Movement, client.Session.TickRate)), 0.02f, 1) : 0;
    }

    /// <summary>Where the killer has aimed.</summary>
    public void ShowReplay(in KillCamState replay) => (m_Scope, m_Crosshair, m_Spread, m_Reload) = (replay.ScopeView, replay.Crosshair && !replay.ScopeView, 8, 0);

    public void Mark(HitKind kind)
    {
        // One shot can hit several players. The most important result stays.
        if (m_MarkLeft <= 0 || kind >= m_Mark)
        {
            m_Mark = kind;
            m_MarkLeft = kind == HitKind.Kill ? KillMarkSeconds : MarkSeconds;
        }
    }

    /// <param name="bearing">See <see cref="HitDirection"/>.</param>
    /// <param name="strength">0 to 1.</param>
    public void AddArc(float bearing, float strength)
    {
        int same = m_Arcs.FindIndex(arc => MathF.Abs(MathF.IEEERemainder(arc.Bearing - bearing, MathF.Tau)) < SameDirection);
        if (same >= 0)
        {
            m_Arcs[same] = (bearing, ArcSeconds, Mathf.Min(1, m_Arcs[same].Strength + strength));
            return;
        }

        if (m_Arcs.Count >= MostArcs)
        {
            m_Arcs.RemoveAt(0);
        }

        m_Arcs.Add((bearing, ArcSeconds, strength));
    }

    public void Clear()
    {
        m_Arcs.Clear();
        m_MarkLeft = 0;
    }

    public override void _Process(double delta)
    {
        m_MarkLeft -= (float)delta;
        for (int i = m_Arcs.Count - 1; i >= 0; i--)
        {
            m_Arcs[i] = m_Arcs[i] with { Left = m_Arcs[i].Left - (float)delta };
            if (m_Arcs[i].Left <= 0)
            {
                m_Arcs.RemoveAt(i);
            }
        }

        bool empty = !m_Crosshair && !m_Scope && m_MarkLeft <= 0 && m_Arcs.Count == 0;
        if (!empty || !m_Empty)
        {
            m_Empty = empty;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        Vector2 center = Size / 2;
        if (m_Scope)
        {
            DrawScope(center);
        }
        else if (m_Crosshair)
        {
            DrawCrosshair(this, center, m_Settings, m_Spread);
        }

        if (m_Reload > 0)
        {
            Vector2 place = center + new Vector2(0, 74);
            DrawArc(place, 15, 0, Mathf.Tau, 40, new Color(0.05f, 0.06f, 0.07f, 0.6f), 5, true);
            DrawArc(place, 15, -Mathf.Pi / 2, (-Mathf.Pi / 2) + (Mathf.Tau * m_Reload), 40, HudTheme.Accent, 3.5f, true);
        }

        if (m_MarkLeft > 0)
        {
            DrawMark(center);
        }

        foreach ((float bearing, float left, float strength) in m_Arcs)
        {
            // Angles of arcs count from the right, those of hits from above.
            float middle = HitDirection.OnScreen(bearing, m_Yaw) - (Mathf.Pi / 2);
            float opacity = Mathf.Clamp(left / ArcSeconds * 1.8f, 0, 1);
            float radius = ArcRadius * m_Settings.HudScale;
            DrawArc(center, radius, middle - ArcHalfWidth, middle + ArcHalfWidth, 24, new Color(0, 0, 0, 0.35f * opacity), 13 + (strength * 6), true);
            DrawArc(center, radius, middle - ArcHalfWidth, middle + ArcHalfWidth, 24, HudTheme.Critical with { A = opacity }, 7 + (strength * 7), true);
            DrawArc(center, radius + 15, middle - (ArcHalfWidth * 0.8f), middle + (ArcHalfWidth * 0.8f), 20, HudTheme.Critical with { A = opacity * 0.45f }, 3, true);
        }
    }

    /// <summary>Also used for the picture in the options.</summary>
    public static void DrawCrosshair(CanvasItem canvas, Vector2 center, UserSettings settings, float spread)
    {
        Color color = HudTheme.CrosshairColors[settings.CrosshairColor].Color;
        var dark = new Color(0, 0, 0, 0.75f);
        float half = settings.CrosshairThickness / 2;
        for (int layer = settings.CrosshairOutline ? 0 : 1; layer < 2; layer++)
        {
            float border = layer == 0 ? 1.2f : 0;
            if (settings.CrosshairLength > 0)
            {
                foreach (Vector2 side in m_Sides)
                {
                    float from = settings.CrosshairGap + spread;
                    canvas.DrawLine(center + (side * (from - border)), center + (side * (from + settings.CrosshairLength + border)), layer == 0 ? dark : color, (half + border) * 2);
                }
            }

            // Without lines there has to be something left to aim with.
            if (settings.CrosshairDot || settings.CrosshairLength <= 0)
            {
                canvas.DrawCircle(center, Mathf.Max(half, 1) + 0.5f + border, layer == 0 ? dark : color);
            }
        }
    }

    private void DrawMark(Vector2 center)
    {
        float total = m_Mark == HitKind.Kill ? KillMarkSeconds : MarkSeconds;
        float age = 1 - (m_MarkLeft / total);
        float opacity = Mathf.Clamp((1 - age) * 2.5f, 0, 1);
        (Color color, float from, float length, float width) = m_Mark switch
        {
            HitKind.Kill => (HudTheme.Critical, 14 + (age * 8), 15f, 4f),
            HitKind.Head => (HudTheme.Accent, 12f, 13f, 3.5f),
            HitKind.Armor => (HudTheme.TeamColor(1).Lerp(Colors.White, 0.45f), 13f, 7f, 3.5f),
            _ => (Colors.White, 12f, 11f, 3f),
        };
        foreach (Vector2 corner in m_Corners)
        {
            Vector2 way = corner.Normalized();
            DrawLine(center + (way * (from - 1)), center + (way * (from + length + 1)), new Color(0, 0, 0, 0.6f * opacity), width + 2);
            DrawLine(center + (way * from), center + (way * (from + length)), color with { A = opacity }, width);
        }

        if (m_Mark == HitKind.Head)
        {
            DrawArc(center, 8, 0, Mathf.Tau, 24, color with { A = opacity }, 2, true);
        }
        else if (m_Mark == HitKind.Armor)
        {
            // Closed like a plate.
            DrawPolyline([center + (Vector2.Up * 26), center + (Vector2.Right * 26), center + (Vector2.Down * 26), center + (Vector2.Left * 26), center + (Vector2.Up * 26)], color with { A = opacity * 0.6f }, 2, true);
        }
    }

    private void DrawScope(Vector2 center)
    {
        float radius = Size.Y * 0.47f;
        // One thick ring covers everything around the circle, whatever the screen format.
        float outer = Size.Length();
        DrawArc(center, (radius + outer) / 2, 0, Mathf.Tau, 128, Colors.Black, outer - radius, true);
        DrawLine(center - new Vector2(radius, 0), center + new Vector2(radius, 0), Colors.Black, 2);
        DrawLine(center - new Vector2(0, radius), center + new Vector2(0, radius), Colors.Black, 2);
        DrawCircle(center, 2.5f, new Color(0.9f, 0.1f, 0.1f));
    }
}

/// <summary>Narrow red border of the screen: strong only for a moment after a hit, faint while there is little health left.</summary>
public sealed partial class HudEdge : TextureRect
{
    /// <summary>Even then everybody next to the border can still be seen.</summary>
    private const float Strongest = 0.6f;
    private const float CriticalOpacity = 0.2f;
    private const float FadePerSecond = 2.2f;

    private static readonly GradientTexture2D m_Ring = new()
    {
        Width = 256,
        Height = 144,
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.5f),
        // The end of the gradient lies in the corners. The middle of each side is at 0.71 of the way.
        FillTo = new Vector2(1.207f, 0.5f),
        Gradient = new Gradient
        {
            Colors = [new Color(0.8f, 0.05f, 0.04f, 0), new Color(0.8f, 0.05f, 0.04f, 0.45f), new Color(0.75f, 0.03f, 0.03f, 1)],
            Offsets = [0.65f, 0.735f, 1],
        },
    };

    private readonly UserSettings m_Settings;
    private float m_Hit;
    private float m_Constant;

    public HudEdge(UserSettings settings)
    {
        m_Settings = settings;
        Texture = m_Ring;
        ExpandMode = ExpandModeEnum.IgnoreSize;
        StretchMode = StretchModeEnum.Scale;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        Visible = false;
    }

    /// <param name="damage">Lost share of the whole health.</param>
    /// <param name="health">Share that is left. The less it is, the stronger the edge.</param>
    public void Hit(float damage, float health) => m_Hit = Mathf.Min(1, m_Hit + 0.35f + damage + ((1 - Mathf.Clamp(health, 0, 1)) * 0.35f));

    public void ShowHealth(float share) => m_Constant = share > 0 && share <= HudVitals.CriticalShare ? CriticalOpacity * (1.3f - (share / HudVitals.CriticalShare * 0.6f)) : 0;

    public void Clear() => m_Hit = m_Constant = 0;

    public override void _Process(double delta)
    {
        m_Hit = Mathf.MoveToward(m_Hit, 0, (float)delta * FadePerSecond);
        float opacity = Mathf.Min(1, ((m_Hit * m_Hit * Strongest) + m_Constant) * m_Settings.HudRedEdge);
        Visible = opacity > 0.004f;
        if (Visible)
        {
            Modulate = Colors.White with { A = opacity };
        }
    }
}
