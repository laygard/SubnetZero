using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Shows where the marked places are and how far away. What is not in the picture sticks to the edge of the screen.</summary>
public sealed partial class HudMarkers : Control
{
    private const float SideBorder = 60;
    private const float TopBorder = 200;
    private const float BottomBorder = 190;
    private const float IconSize = 9;
    private const float LabelHeight = 3.2f;
    private const float AimRadius = 110;

    private readonly UserSettings m_Settings;
    private readonly List<(Vector2 Place, Vector2? Way, Color Color, string Label, string Distance, float Opacity)> m_Shown = [];

    public HudMarkers(UserSettings settings)
    {
        m_Settings = settings;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public void Show(IEnumerable<MarkerMessage> markers, in HudView view, bool visible)
    {
        bool before = m_Shown.Count > 0;
        m_Shown.Clear();
        foreach (MarkerMessage marker in visible ? markers : [])
        {
            Vector3 way = WorldView.ToGodot(marker.Position) - view.Eye;
            // Whoever stands inside sees the ring.
            if (new Vector2(way.X, way.Z).Length() > marker.Radius)
            {
                (Vector2 Place, Vector2? Way, Color Color, string Label, string Distance, float Opacity) found = Find(marker, way, view);
                // The huge arrow itself is enough, only outside of the picture one has to be told where it is.
                if (!marker.Arrow || found.Way is not null)
                {
                    m_Shown.Add(found);
                }
            }
        }

        KeepApart();
        if (before || m_Shown.Count > 0)
        {
            QueueRedraw();
        }
    }

    /// <summary>The flag in somebody's hands is right at its home at first. Two names on top of each other cannot be read, so one of them moves up.</summary>
    private void KeepApart()
    {
        var room = new Vector2(120, 66) * m_Settings.HudScale;
        for (int i = m_Shown.Count - 1; i >= 0; i--)
        {
            for (int k = m_Shown.Count - 1; k > i; k--)
            {
                (Vector2 place, Vector2? way, Color color, string label, string distance, float opacity) = m_Shown[k];
                Vector2 between = (m_Shown[i].Place - place).Abs();
                if (between.X >= room.X || between.Y >= room.Y)
                {
                    continue;
                }

                if (label == m_Shown[i].Label && color == m_Shown[i].Color)
                {
                    m_Shown.RemoveAt(k);
                    continue;
                }

                m_Shown[i] = m_Shown[i] with { Place = new Vector2(m_Shown[i].Place.X, place.Y - room.Y) };
            }
        }
    }

    private (Vector2, Vector2?, Color, string, string, float) Find(MarkerMessage marker, Vector3 way, in HudView view)
    {
        string distance = Loca.Text("hud.meters", Mathf.RoundToInt(way.Length()));
        Color color = HudTheme.MarkerColor(marker.Color);
        string label = Loca.Message(marker.Label);

        // Turned into the view of the player: right, up and forward.
        (float sinYaw, float cosYaw) = MathF.SinCos(view.Yaw);
        (float sinPitch, float cosPitch) = MathF.SinCos(view.Pitch);
        float height = way.Y + LabelHeight;
        float right = (way.X * cosYaw) - (way.Z * sinYaw);
        float ahead = (-way.X * sinYaw) - (way.Z * cosYaw);
        float forward = (ahead * cosPitch) + (height * sinPitch);
        float up = (height * cosPitch) - (ahead * sinPitch);

        Vector2 middle = Size / 2;
        float scale = m_Settings.HudScale;
        var area = new Rect2(SideBorder * scale, TopBorder * scale, Size.X - (2 * SideBorder * scale), Size.Y - ((TopBorder + BottomBorder) * scale));
        if (forward > 0.1f)
        {
            float pixels = middle.Y / Mathf.Tan(Mathf.DegToRad(view.Fov) / 2);
            Vector2 place = middle + (new Vector2(right, -up) * pixels / forward);
            if (area.HasPoint(place))
            {
                // Nobody should be hidden behind it while the player is aiming.
                float opacity = place.DistanceTo(middle) < AimRadius * scale ? 0.4f : 1;
                return (place, null, color, label, distance, opacity);
            }

            if (area.Size.X > 0 && place.X > area.Position.X && place.X < area.End.X)
            {
                return (new Vector2(place.X, Mathf.Clamp(place.Y, area.Position.Y, area.End.Y)), new Vector2(0, place.Y < middle.Y ? -1 : 1), color, label, distance, 1);
            }
        }

        // To the side or behind: the edge towards which one has to turn.
        float side = right < 0 ? -1 : 1;
        return (new Vector2(side < 0 ? area.Position.X : area.End.X, middle.Y), new Vector2(side, 0), color, label, distance, 1);
    }

    public override void _Draw()
    {
        float scale = m_Settings.HudScale;
        // The first one is drawn last and lies on top.
        foreach ((Vector2 place, Vector2? way, Color color, string label, string distance, float opacity) in Enumerable.Reverse(m_Shown))
        {
            float size = IconSize * scale;
            Vector2[] shape = way is Vector2 direction
                ? [place + (direction * size * 1.3f), place + (direction.Orthogonal() * size) - (direction * size * 0.6f), place - (direction.Orthogonal() * size) - (direction * size * 0.6f)]
                : [place + (Vector2.Up * size), place + (Vector2.Right * size), place + (Vector2.Down * size), place + (Vector2.Left * size)];
            DrawColoredPolygon(shape, color with { A = opacity });
            DrawPolyline([.. shape, shape[0]], new Color(0, 0, 0, 0.8f * opacity), 2, true);

            HorizontalAlignment alignment = way is not Vector2 side || side.X == 0 ? HorizontalAlignment.Center : side.X < 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            Write(place + new Vector2(0, -16 * scale), label, (int)(16 * scale), alignment, color with { A = opacity });
            Write(place + new Vector2(0, 28 * scale), distance, (int)(16 * scale), alignment, HudTheme.Text with { A = opacity });
        }
    }

    private void Write(Vector2 place, string text, int size, HorizontalAlignment alignment, Color color)
    {
        const float width = 400;
        float left = alignment switch { HorizontalAlignment.Left => -IconSize, HorizontalAlignment.Right => IconSize - width, _ => -width / 2 };
        DrawStringOutline(HudTheme.Font, place + new Vector2(left, 0), text, alignment, width, size, 5, new Color(0, 0, 0, 0.8f * color.A));
        DrawString(HudTheme.Font, place + new Vector2(left, 0), text, alignment, width, size, color);
    }
}
