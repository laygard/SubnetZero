using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Windows that crack and break.</summary>
public sealed partial class WorldView
{
    private const float GlassDistance = 48;

    /// <summary>An explosion breaks many windows at once. More sounds than this would only be noise.</summary>
    private const int GlassSoundsAtOnce = 3;
    private const double GlassPause = 0.15;

    private static readonly string[] m_CarGlassSounds = ["base:assets/sounds/break_glass.wav"];
    private static readonly string[] m_GlassBreakSounds = ["base:assets/sounds/break_glass.wav"];

    private readonly List<double> m_GlassSounds = [];
    private GlassPanes? m_Glass;

    private void AddGlass(GameMap map, ModAssets.MapModel model)
    {
        m_Impacts.Glass = m_Glass = new GlassPanes(model.Glass.Length == map.Panes.Count ? map.Panes : [], model.Glass, m_Impacts.RestOf);
        m_Map.AddChild(m_Glass);
    }

    /// <summary>Follows what the client knows. Does nothing as long as nothing changes.</summary>
    public void ShowGlass(PaneField field) => m_Glass?.Show(field);

    /// <param name="place">-1 to 1 from the middle to the edges.</param>
    public void HitGlass(int index, PaneStage stage, System.Numerics.Vector2 place, Vector3 direction)
    {
        if (m_Glass is null || m_GameMap is null || index >= m_GameMap.Panes.Count)
        {
            return;
        }

        MapPane pane = m_GameMap.Panes[index];
        Vector3 point = ToGodot(pane.Center + (pane.Right * place.X) + (pane.Up * place.Y));
        m_Glass.Hit(index, stage, place, direction);
        if (stage == PaneStage.Broken)
        {
            PlayGlass(m_GlassBreakSounds, point);
        }

        if (stage == PaneStage.Broken || pane.IsClear)
        {
            m_Impacts.ShowGlass(point, pane.IsClear ? direction : ToGodot(pane.Normal), Eye);
        }

        if (stage == PaneStage.Cracked && pane.IsClear)
        {
            PlayImpact(SurfaceKind.Glass, point);
        }
    }

    public void BreakCarWindow(DecorPiece piece, Vector3 direction)
    {
        System.Numerics.Vector3 way = piece.Type.Outside!.Value, size = piece.Type.Extent;
        way = System.Numerics.Vector3.Normalize(way with { Y = 0 });
        System.Numerics.Vector3 right = System.Numerics.Vector3.Cross(System.Numerics.Vector3.UnitY, way);
        float half = ((System.Math.Abs(right.X) * size.X) + (System.Math.Abs(right.Z) * size.Z)) / 2;
        m_Glass?.Crumble(new MapPane(piece.Center, DecorInfo.Turn(right, piece.Yaw) * half, new System.Numerics.Vector3(0, size.Y / 2, 0), true), direction);
        PlayGlass(m_CarGlassSounds, ToGodot(piece.Center));
    }

    private void PlayGlass(string[] files, Vector3 place)
    {
        m_GlassSounds.RemoveAll(time => m_Time - time > GlassPause);
        if (m_GlassSounds.Count < GlassSoundsAtOnce)
        {
            m_GlassSounds.Add(m_Time);
            PlayAny(files, place, GlassDistance);
        }
    }
}
