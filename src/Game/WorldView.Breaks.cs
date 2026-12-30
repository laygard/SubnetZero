using System.Collections.Generic;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Walls that explosions open.</summary>
public sealed partial class WorldView
{
    private static readonly Dictionary<BreachKind, (string[] Sounds, Color Dust, SurfaceKind Surface)> m_BreakLooks = new()
    {
        [BreachKind.Concrete] = (["base:assets/sounds/break_ceramic.wav", "base:assets/sounds/explosion_3.wav"], new Color(0.62f, 0.6f, 0.56f), SurfaceKind.Concrete),
        [BreachKind.Brick] = (["base:assets/sounds/break_ceramic.wav", "base:assets/sounds/explosion_3.wav"], new Color(0.66f, 0.55f, 0.47f), SurfaceKind.Concrete),
        [BreachKind.Sheet] = (["base:assets/sounds/break_metal.wav"], new Color(0.45f, 0.45f, 0.45f), SurfaceKind.Metal),
        [BreachKind.Wood] = (["base:assets/sounds/break_wood.wav"], new Color(0.62f, 0.52f, 0.4f), SurfaceKind.Wood),
    };

    private WallBreaks? m_Breaks;

    /// <summary>A wall breaks right now. <see cref="ShowWalls"/> changes the wall itself.</summary>
    public void BreakWall(GameMap map, int index, bool open, Vector3 direction)
    {
        if (m_Breaks is null || index >= map.Breaches.Count)
        {
            return;
        }

        Breach breach = map.Breaches[index];
        m_Breaks.Push(index, direction);
        (string[] sounds, Color dust, SurfaceKind surface) = m_BreakLooks[breach.Kind];
        Vector3 middle = ToGodot(breach.Center);
        foreach (string sound in sounds)
        {
            PlayAny([sound], middle, open ? 60 : 35);
        }

        m_Impacts.ShowBreak(middle, direction, (float)breach.HalfSize.X * (open ? 0.8f : 0.3f), surface, dust, open);
    }

    /// <summary>Follows what the client knows. Does nothing as long as nothing changes.</summary>
    /// <param name="map">Another state of the map that was built.</param>
    public void ShowWalls(GameMap map)
    {
        if (m_Breaks is null || m_GameMap is null || m_GameMap == map || m_GameMap.Original != map.Original)
        {
            return;
        }

        m_GameMap = map;
        m_Impacts.UseState(map);
        foreach (int index in m_Breaks.Show(map.Stages))
        {
            if (index < map.Stages.Count && map.Stages[index] != 0)
            {
                // What was on the wall must not stay in the air.
                Breach breach = map.Breaches[index];
                WallLine edge = HoleBuilder.EdgeOf(breach, (BreachStage)map.Stages[index]);
                var bounds = new Godot.Aabb(WallCutter.ToMap(breach, edge.Points[0], -breach.HalfDepth), Vector3.Zero);
                foreach (Vector2 point in edge.Points)
                {
                    bounds = bounds.Expand(WallCutter.ToMap(breach, point, -breach.HalfDepth)).Expand(WallCutter.ToMap(breach, point, breach.HalfDepth));
                }

                var whole = new Godot.Aabb(ToGodot(breach.Bounds.Min), ToGodot(breach.Bounds.Max - breach.Bounds.Min));
                Vector3 middle = WallCutter.ToMap(breach, Vector2.Zero, 0), right = WallCutter.ToMap(breach, Vector2.Right, 0) - middle, up = WallCutter.ToMap(breach, Vector2.Down, 0) - middle;
                m_Impacts.Forget(bounds.Grow(WallCutter.Margin), whole.Grow(WallCutter.Margin), place =>
                    // The collision still reaches a little into the hole that everybody sees. Nothing may lie on that.
                    Geometry2D.IsPointInPolygon(new Vector2((place - middle).Dot(right), (place - middle).Dot(up)), edge.Points) ? place with { Y = bounds.Position.Y + (breach.IsCeiling ? -0.02f : 0.05f) } : place + (Vector3.Up * 0.05f));
            }
        }
    }
}
