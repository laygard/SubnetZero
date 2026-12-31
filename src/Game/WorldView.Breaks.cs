using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Walls that explosions open.</summary>
public sealed partial class WorldView
{
    private static readonly Dictionary<BreachKind, (string Sound, Color Dust, SurfaceKind Surface)> m_BreakLooks = new()
    {
        [BreachKind.Concrete] = ("concrete", new Color(0.62f, 0.6f, 0.56f), SurfaceKind.Concrete),
        [BreachKind.Brick] = ("brick", new Color(0.66f, 0.55f, 0.47f), SurfaceKind.Concrete),
        [BreachKind.Sheet] = ("sheet", new Color(0.45f, 0.45f, 0.45f), SurfaceKind.Metal),
        [BreachKind.Wood] = ("wood", new Color(0.62f, 0.52f, 0.4f), SurfaceKind.Wood),
    };

    private WallBreaks? m_Breaks;

    /// <summary>Skirtings and ducts on walls that can be blown up, with the number of the wall.</summary>
    private readonly List<(int Breach, Node3D Node)> m_OnBreaches = [];

    /// <summary>What sits on a piece of wall goes with it.</summary>
    private void TakeFromWall(GameMap map, MapDetail detail, Node3D node)
    {
        for (int i = 0; i < map.Breaches.Count; i++)
        {
            Core.Aabb wall = map.Breaches[i].Bounds;
            System.Numerics.Vector3 reach = new(0.08f), place = detail.Position;
            if (detail.Model.Contains("/fittings.", System.StringComparison.Ordinal) && System.Numerics.Vector3.Min(place, wall.Min - reach) == wall.Min - reach && System.Numerics.Vector3.Max(place, wall.Max + reach) == wall.Max + reach)
            {
                m_OnBreaches.Add((i, node));
            }
        }
    }

    /// <summary>Three takes of a hole, and at the end the one where the wall only gets cracks.</summary>
    private static string[] BreakSounds(string wall) => [.. new[] { "1", "2", "3", "crack" }.Select(take => $"base:assets/sounds/wall_{wall}_{take}.ogg")];

    /// <summary>A wall breaks right now. <see cref="ShowWalls"/> changes the wall itself.</summary>
    public void BreakWall(GameMap map, int index, bool open, Vector3 direction)
    {
        if (m_Breaks is null || index >= map.Breaches.Count)
        {
            return;
        }

        Breach breach = map.Breaches[index];
        m_Breaks.Push(index, direction);
        (string name, Color dust, SurfaceKind surface) = m_BreakLooks[breach.Kind];
        Vector3 middle = ToGodot(breach.Center);
        PlayAny(open ? BreakSounds(name)[..^1] : BreakSounds(name)[^1..], middle, open ? 60 : 35);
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
            RenewMirrors(ToGodot(map.Breaches[index].Center));
            foreach ((int breach, Node3D node) in m_OnBreaches)
            {
                if (breach == index && IsInstanceValid(node))
                {
                    node.Visible = index >= map.Stages.Count || (BreachStage)map.Stages[index] != BreachStage.Open;
                }
            }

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
