using System;
using Godot;

namespace SubnetZero.Game;

/// <summary>Broken pieces that lie on the ground until the next round. Many at once, in one draw call.</summary>
public sealed partial class ChunkLayer : MultiMeshInstance3D
{
    private const float FallSeconds = 0.55f;

    private readonly (Vector3 From, Vector3 To, Basis Turn, float Born)[] m_Falling;
    private float m_Now;
    private int m_Next;
    private bool m_Busy;

    public ChunkLayer(int capacity)
    {
        m_Falling = new (Vector3, Vector3, Basis, float)[capacity];
        Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = CreateChunk(),
            InstanceCount = capacity,
            VisibleInstanceCount = 0,
        };
        CustomAabb = new Aabb(new Vector3(-500, -200, -500), new Vector3(1000, 400, 1000));
    }

    /// <param name="shape">Length of the three sides in meters.</param>
    public void Add(Vector3 from, Vector3 ground, Vector3 shape, Color color)
    {
        int index = m_Next;
        m_Next = (m_Next + 1) % m_Falling.Length;
        Basis turn = new Basis(Vector3.Up, GD.Randf() * Mathf.Tau) * new Basis(Vector3.Right, (GD.Randf() - 0.5f) * 0.5f) * Basis.FromScale(shape);
        m_Falling[index] = (from, ground + (Vector3.Up * shape.Y * 0.32f), turn, m_Now);
        Multimesh.VisibleInstanceCount = Math.Max(Multimesh.VisibleInstanceCount, index + 1);
        Multimesh.SetInstanceTransform(index, new Transform3D(turn, from));
        Multimesh.SetInstanceColor(index, color);
        m_Busy = true;
    }

    /// <summary>What lies in this place falls again, because the ground below it may be gone.</summary>
    /// <param name="ground">Finds the ground below a point. Without any the piece disappears.</param>
    public void Drop(Aabb place, Func<Vector3, Vector3?> ground)
    {
        for (int i = 0; i < Multimesh.VisibleInstanceCount; i++)
        {
            (_, Vector3 to, Basis turn, _) = m_Falling[i];
            if (!place.HasPoint(to))
            {
                continue;
            }

            float height = turn.Scale.Y * 0.32f;
            Vector3 low = ground(to) ?? (to + (Vector3.Down * 100));
            if (to.Y - height - low.Y > 0.03f)
            {
                m_Falling[i] = (to, low + (Vector3.Up * height), turn, m_Now);
                m_Busy = true;
            }
        }
    }

    public void Clear()
    {
        Multimesh.VisibleInstanceCount = 0;
        m_Next = 0;
        Array.Clear(m_Falling);
    }

    public override void _Process(double delta)
    {
        m_Now += (float)delta;
        if (!m_Busy)
        {
            return;
        }

        m_Busy = false;
        for (int i = 0; i < Multimesh.VisibleInstanceCount; i++)
        {
            (Vector3 from, Vector3 to, Basis turn, float born) = m_Falling[i];
            float age = (m_Now - born) / FallSeconds;
            if (age > 1.3f)
            {
                continue;
            }

            m_Busy = true;
            float share = Mathf.Clamp(age, 0, 1);
            Vector3 place = from.Lerp(to, share);
            // Sideways at the same speed, down faster and faster
            place.Y = Mathf.Lerp(from.Y, to.Y, share * share);
            Multimesh.SetInstanceTransform(i, new Transform3D(new Basis(new Vector3(0.6f, 0.2f, 0.77f).Normalized(), (1 - share) * 9) * turn, place));
        }
    }

    /// <summary>A stone with eight uneven corners.</summary>
    private static ArrayMesh CreateChunk()
    {
        Vector3[] corners =
        [
            new(-0.45f, -0.4f, -0.36f), new(0.42f, -0.4f, -0.45f), new(0.5f, -0.42f, 0.32f), new(-0.34f, -0.4f, 0.46f),
            new(-0.3f, 0.3f, -0.26f), new(0.24f, 0.42f, -0.3f), new(0.34f, 0.26f, 0.2f), new(-0.24f, 0.4f, 0.28f),
        ];
        int[][] sides = [[4, 5, 6, 7], [1, 0, 3, 2], [0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7]];
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        foreach (int[] side in sides)
        {
            foreach (int[] triangle in (int[][])[[side[0], side[1], side[2]], [side[0], side[2], side[3]]])
            {
                Vector3 normal = (corners[triangle[1]] - corners[triangle[0]]).Cross(corners[triangle[2]] - corners[triangle[0]]).Normalized();
                // The front of a triangle runs clockwise.
                bool turned = normal.Dot(corners[triangle[0]]) < 0;
                foreach (int corner in turned ? triangle : [triangle[0], triangle[2], triangle[1]])
                {
                    tool.SetNormal(turned ? -normal : normal);
                    tool.AddVertex(corners[corner]);
                }
            }
        }

        ArrayMesh mesh = tool.Commit();
        mesh.SurfaceSetMaterial(0, new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.95f });
        return mesh;
    }
}
