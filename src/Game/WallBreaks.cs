using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Shows which walls of the map are cracked or open. Their pieces are cut out of the model once, when the map is loaded.</summary>
public sealed partial class WallBreaks : Node3D
{
    private readonly GameMap m_Map;
    private readonly SurfaceMap m_Surfaces;
    private readonly Func<string, Material> m_Wall;

    /// <summary>For every wall: what falls first, what falls then, and the two holes as soon as somebody has seen them.</summary>
    private readonly MeshInstance3D?[,] m_Rings;
    private readonly MeshInstance3D?[] m_Holes;
    private readonly byte[] m_Shown;
    private readonly float[] m_Away;

    /// <param name="map">Without any holes.</param>
    /// <param name="model">Already has its materials.</param>
    public WallBreaks(GameMap map, Node3D? model, SurfaceMap surfaces, Func<string, Material> wall)
    {
        (m_Map, m_Surfaces, m_Wall) = (map, surfaces, wall);
        int count = map.Breaches.Count;
        (m_Rings, m_Holes, m_Shown, m_Away) = (new MeshInstance3D?[count, 2], new MeshInstance3D?[count], new byte[count], new float[count]);
        if (model is null || count == 0)
        {
            return;
        }

        List<WallCutter.Piece> pieces = WallCutter.Cut(model, [.. map.Breaches.Select(breach => (breach, (WallLine[])[HoleBuilder.EdgeOf(breach, BreachStage.Cracked), HoleBuilder.EdgeOf(breach, BreachStage.Open)]))]);
        for (int i = 0; i < count; i++)
        {
            for (int ring = 0; ring < 2; ring++)
            {
                ArrayMesh mesh = WallCutter.Join(pieces.Where(piece => piece.Breach == map.Breaches[i] && piece.Ring == ring));
                AddChild(m_Rings[i, ring] = new MeshInstance3D { Mesh = mesh, GIMode = GeometryInstance3D.GIModeEnum.Static });
            }
        }
    }

    /// <summary>The next change of this wall comes from there.</summary>
    public void Push(int index, Vector3 direction)
    {
        if (index < m_Away.Length)
        {
            m_Away[index] = direction[m_Map.Breaches[index].Axis];
        }
    }

    /// <summary>The material that covers most of what falls out of the wall.</summary>
    private Material? SkinOf(int index) => m_Rings[index, 1]?.Mesh is ArrayMesh mesh && mesh.GetSurfaceCount() > 0
        ? mesh.SurfaceGetMaterial(Enumerable.Range(0, mesh.GetSurfaceCount()).MaxBy(mesh.SurfaceGetArrayLen))
        : null;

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
            if (m_Rings[i, 0] is MeshInstance3D core && m_Rings[i, 1] is MeshInstance3D ring)
            {
                (core.Visible, ring.Visible) = (stage == 0, stage < (byte)BreachStage.Open);
            }

            if (stage != 0)
            {
                AddChild(m_Holes[i] = new MeshInstance3D
                {
                    Mesh = HoleBuilder.Create(m_Map.Breaches[i], (BreachStage)stage, m_Map, m_Surfaces, m_Wall, SkinOf(i), m_Away[i], i),
                    GIMode = GeometryInstance3D.GIModeEnum.Static,
                });
            }
        }

        return changed;
    }
}
