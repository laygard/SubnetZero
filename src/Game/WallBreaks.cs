using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Shows which walls of the map are cracked or open. Their pieces were cut out of the model when it was read.</summary>
public sealed partial class WallBreaks : Node3D
{
    private readonly GameMap m_Map;
    private readonly WallCutter.Parts m_Walls;
    private readonly HoleBuilder.Materials m_Materials;
    private readonly MeshInstance3D?[] m_Holes;
    private readonly byte[] m_Shown;
    private readonly float[] m_Away;

    /// <summary>All holes that may be needed. Whoever asks first calculates it, usually the thread in the background.</summary>
    private readonly ConcurrentDictionary<(int Index, byte Stage, bool Forward), Lazy<HoleBuilder.Shape>> m_Shapes = [];
    private volatile bool m_Closed;

    /// <param name="map">Without any holes.</param>
    /// <param name="walls">Parts of the model, already with their materials.</param>
    public WallBreaks(GameMap map, WallCutter.Parts walls, SurfaceMap surfaces, Func<string, Material> wall)
    {
        (m_Map, m_Walls) = (map, walls);
        int count = map.Breaches.Count;
        (m_Holes, m_Shown, m_Away) = (new MeshInstance3D?[count], new byte[count], new float[count]);
        m_Materials = new HoleBuilder.Materials(wall("base:concrete"), wall("base:brick"));
        for (int i = 0; i < count; i++)
        {
            WallCutter.Skin? skin = i < walls.Skins.Length ? walls.Skins[i] : null;
            HoleBuilder.Paint? paint = skin is null ? null : new(wall(skin.Name), skin.Tint);
            foreach (byte stage in new byte[] { 1, 2 })
            {
                foreach (bool forward in new[] { true, false })
                {
                    int index = i;
                    m_Shapes[(i, stage, forward)] = new(() => HoleBuilder.Create(map.Breaches[index], (BreachStage)stage, map, surfaces, m_Materials, paint, forward ? 1 : -1, index));
                }
            }
        }
    }

    public override void _Ready()
    {
        List<Lazy<HoleBuilder.Shape>> shapes = [.. m_Shapes.OrderBy(entry => entry.Key).Select(entry => entry.Value)];
        Task.Run(() =>
        {
            foreach (Lazy<HoleBuilder.Shape> shape in shapes)
            {
                if (m_Closed)
                {
                    return;
                }

                _ = shape.Value;
            }
        });
    }

    public override void _ExitTree() => m_Closed = true;

    /// <summary>A tiny piece of every material that a hole can have, or null if no wall can break.</summary>
    public MeshInstance3D? CreateSamples() => m_Map.Breaches.Count == 0 ? null : new MeshInstance3D { Mesh = HoleBuilder.CreateSamples(m_Materials) };

    /// <summary>The next change of this wall comes from there.</summary>
    public void Push(int index, Vector3 direction)
    {
        if (index < m_Away.Length)
        {
            m_Away[index] = direction[m_Map.Breaches[index].Axis];
        }
    }

    /// <summary>Returns the numbers of all walls that look different now.</summary>
    public List<int> Show(IReadOnlyList<byte> stages)
    {
        List<int> changed = [];
        for (int i = 0; i < m_Shown.Length; i++)
        {
            byte stage = i < stages.Count ? stages[i] : (byte)0;
            if (stage == m_Shown[i])
            {
                continue;
            }

            m_Shown[i] = stage;
            changed.Add(i);
            m_Holes[i]?.QueueFree();
            m_Holes[i] = null;
            if (i < m_Walls.Rings.GetLength(0))
            {
                m_Walls.Rings[i, 0].Visible = stage == 0;
                m_Walls.Rings[i, 1].Visible = stage < (byte)BreachStage.Open;
            }

            if (stage != 0)
            {
                AddChild(m_Holes[i] = new MeshInstance3D { Mesh = HoleBuilder.ToMesh(m_Shapes[(i, stage, m_Away[i] >= 0)].Value), GIMode = GeometryInstance3D.GIModeEnum.Static });
            }
        }

        return changed;
    }
}
