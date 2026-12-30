using System;
using System.Collections.Generic;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>What the camera of the player shows. The small map and the directions of hits depend on it.</summary>
/// <param name="Fov">Vertical field of view in degrees.</param>
/// <param name="Smoke">Thickness of the smoke at a place in the world, or null if there is none anywhere.</param>
public readonly record struct HudView(Vector3 Eye, float Yaw, float Pitch, float Fov, Func<System.Numerics.Vector3, float>? Smoke);

/// <summary>Small map of the surroundings that turns with the player, with a compass above it.</summary>
public sealed partial class HudRadar : HudPart
{
    private const float PartWidth = 256;
    private const float CompassHeight = 30;
    private const float PictureSize = 248;
    private const float PixelsPerMeter = 4.6f;
    private const float PixelsPerDegree = 1.35f;
    private const double LookSeconds = 0.1;
    private const float ConeRadius = 90;

    private readonly Radar m_Radar = new();
    private readonly Control m_Picture = new() { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(4, CompassHeight), Size = new Vector2(PictureSize, PictureSize) };
    private readonly string[] m_Winds = Loca.Text("hud.winds").Split(' ');
    private readonly Dictionary<ushort, byte> m_Teams = [];
    private IReadOnlyList<RadarDot> m_Dots = [];
    private GameMap? m_Map;
    private HudView m_View;
    private IReadOnlyCollection<MarkerMessage> m_Markers = [];
    private byte m_Team;
    private double m_LookedAt;
    private double m_Time;

    // More of the map is in front of the player than behind.
    private static readonly Vector2 m_Center = new(PictureSize / 2, PictureSize * 0.57f);

    public HudRadar()
    {
        Place(LayoutPreset.TopLeft, new Vector2(28, 28), new Vector2(PartWidth, CompassHeight + PictureSize + 6));
        AddChild(m_Picture);
        m_Picture.Draw += DrawPicture;
    }

    public void Show(GameClient client, in HudView view, bool blind, double delta)
    {
        m_Time += delta;
        m_View = view;
        m_Markers = client.OtherMarkers;
        m_Team = client.Session.HasTeams ? client.Team : (byte)0;
        if (m_Map != client.Map.Original)
        {
            m_Map = client.Map.Original;
            m_Radar.Clear();
        }

        if (m_Time - m_LookedAt >= LookSeconds)
        {
            m_LookedAt = m_Time;
            IReadOnlyList<PlayerSnapshot> players = client.GetRemotePlayers();
            m_Teams.Clear();
            foreach (PlayerSnapshot player in players)
            {
                m_Teams[player.PlayerId] = player.Team;
            }

            float halfHeight = Mathf.DegToRad(view.Fov) / 2;
            Vector2 screen = GetViewportRect().Size;
            float halfWidth = Mathf.Atan(Mathf.Tan(halfHeight) * screen.X / screen.Y);
            m_Dots = m_Radar.Update(
                client.Map, players, m_Team, id => client.GetDisguise(id) is not null,
                new RadarView(new System.Numerics.Vector3(view.Eye.X, view.Eye.Y, view.Eye.Z), view.Yaw, view.Pitch, halfWidth, halfHeight, view.Smoke, blind), m_Time);
        }

        QueueRedraw();
        m_Picture.QueueRedraw();
    }

    public override void _Draw()
    {
        DrawStyleBox(HudTheme.Panel(), new Rect2(Vector2.Zero, Size));
        DrawRect(new Rect2(0, 0, 3, 26), HudTheme.Accent);
        float heading = Mathf.PosMod(-Mathf.RadToDeg(m_View.Yaw), 360);
        for (int mark = 0; mark < 24; mark++)
        {
            float offset = Mathf.PosMod((mark * 15) - heading + 180, 360) - 180;
            float x = (PartWidth / 2) + (offset * PixelsPerDegree);
            if (Mathf.Abs(offset) > 82)
            {
                continue;
            }

            Color color = (mark == 0 ? HudTheme.Accent : HudTheme.Text) with { A = 1 - (Mathf.Abs(offset) / 105) };
            if (mark % 3 == 0 && mark / 3 < m_Winds.Length)
            {
                DrawString(HudTheme.Font, new Vector2(x - 20, 20), m_Winds[mark / 3], HorizontalAlignment.Center, 40, 15, color);
            }
            else
            {
                DrawRect(new Rect2(x - 1, 11, 2, 7), color);
            }
        }

        DrawColoredPolygon([new Vector2((PartWidth / 2) - 5, CompassHeight), new Vector2((PartWidth / 2) + 5, CompassHeight), new Vector2(PartWidth / 2, CompassHeight - 6)], HudTheme.Accent);
    }

    private void DrawPicture()
    {
        if (m_Map is null)
        {
            return;
        }

        MapPicture map = MapPicture.Of(m_Map, m_View.Eye.Y - (PlayerState.StandingHeight - PlayerState.EyeBelowTop));
        System.Numerics.Vector2 pixel = map.Plan.ToPixel(new System.Numerics.Vector3(m_View.Eye.X, 0, m_View.Eye.Z));
        m_Picture.DrawSetTransform(m_Center, m_View.Yaw, Vector2.One * (PixelsPerMeter / map.Plan.PixelsPerMeter));
        m_Picture.DrawTexture(map.Texture, new Vector2(-pixel.X, -pixel.Y), new Color(1, 1, 1, 0.9f));
        m_Picture.DrawSetTransform(Vector2.Zero);

        float half = Mathf.Atan(Mathf.Tan(Mathf.DegToRad(m_View.Fov) / 2) * 16 / 9);
        m_Picture.DrawColoredPolygon(
            [m_Center, m_Center + (Vector2.Up.Rotated(-half) * ConeRadius), m_Center + (Vector2.Up.Rotated(-half / 2) * ConeRadius), m_Center + (Vector2.Up * ConeRadius), m_Center + (Vector2.Up.Rotated(half / 2) * ConeRadius), m_Center + (Vector2.Up.Rotated(half) * ConeRadius)],
            new Color(1, 1, 1, 0.1f));
        foreach ((string letter, System.Numerics.Vector3 position) in map.Sites)
        {
            Vector2 place = OnMap(position, 14);
            m_Picture.DrawString(HudTheme.Font, place + new Vector2(-20, 8), letter, HorizontalAlignment.Center, 40, 22, HudTheme.Accent);
        }

        foreach (MarkerMessage marker in m_Markers)
        {
            Vector2 place = OnMap(marker.Position, 10);
            Color color = HudTheme.MarkerColor(marker.Color);
            float radius = Mathf.Max(marker.Radius * PixelsPerMeter, 6);
            m_Picture.DrawCircle(place, radius, color with { A = 0.2f });
            m_Picture.DrawArc(place, radius, 0, Mathf.Tau, 40, color, 2.5f, true);
        }

        foreach (RadarDot dot in m_Dots)
        {
            Vector2 place = OnMap(dot.Position, 8);
            float opacity = 1 - (dot.Age / (float)Radar.MemorySeconds * 0.75f);
            if (dot.Friend)
            {
                m_Picture.DrawCircle(place, 7, new Color(0.04f, 0.05f, 0.06f));
                m_Picture.DrawCircle(place, 5, HudTheme.TeamColor(m_Team));
                continue;
            }

            // Another shape as well, so that nobody has to rely on colors.
            byte team = m_Teams.GetValueOrDefault(dot.PlayerId);
            DrawDiamond(place, 9, new Color(0.04f, 0.05f, 0.06f, opacity));
            DrawDiamond(place, 7, (team == 0 ? HudTheme.TeamColor(2) : HudTheme.TeamColor(team)) with { A = opacity });
        }

        m_Picture.DrawColoredPolygon(Arrow(1.25f), new Color(0.04f, 0.05f, 0.06f));
        m_Picture.DrawColoredPolygon(Arrow(1), Colors.White);
    }

    private static Vector2[] Arrow(float scale) =>
        [m_Center + (new Vector2(0, -10) * scale), m_Center + (new Vector2(8, 9) * scale), m_Center + (new Vector2(0, 4) * scale), m_Center + (new Vector2(-8, 9) * scale)];

    private void DrawDiamond(Vector2 place, float radius, Color color) =>
        m_Picture.DrawColoredPolygon([place + (Vector2.Up * radius), place + (Vector2.Right * radius), place + (Vector2.Down * radius), place + (Vector2.Left * radius)], color);

    /// <summary>Whatever is too far away sticks to the border, in the right direction.</summary>
    private Vector2 OnMap(System.Numerics.Vector3 position, float border)
    {
        Vector2 way = (new Vector2(position.X - m_View.Eye.X, position.Z - m_View.Eye.Z) * PixelsPerMeter).Rotated(m_View.Yaw);
        float share = 1;
        share = way.X > 0 ? Mathf.Min(share, (PictureSize - border - m_Center.X) / way.X) : way.X < 0 ? Mathf.Min(share, (border - m_Center.X) / way.X) : share;
        share = way.Y > 0 ? Mathf.Min(share, (PictureSize - border - m_Center.Y) / way.Y) : way.Y < 0 ? Mathf.Min(share, (border - m_Center.Y) / way.Y) : share;
        return m_Center + (way * share);
    }
}
