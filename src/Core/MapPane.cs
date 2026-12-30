using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

public enum PaneStage : byte
{
    Whole,
    Cracked,
    Broken,
}

/// <summary>One sheet of glass in the model of a map: a window in front of a wall, or one that can be seen through.</summary>
/// <param name="Right">From the middle to the right edge, seen from outside.</param>
/// <param name="Up">From the middle to the upper edge.</param>
/// <param name="IsClear">Nothing is behind it. It breaks from both sides, and whoever runs through it breaks it, too.</param>
public sealed record MapPane(Vector3 Center, Vector3 Right, Vector3 Up, bool IsClear)
{
    /// <summary>The collision may end this far in front of the glass.</summary>
    public const float Depth = 0.3f;

    public Vector3 Normal { get; } = Vector3.Normalize(Vector3.Cross(Right, Up));

    /// <summary>Half of the width and height in meters.</summary>
    public Vector2 HalfSize { get; } = new(Right.Length(), Up.Length());

    public float Area => HalfSize.X * HalfSize.Y * 4;

    /// <summary>Large sheets endure more, so that one sees the cracks before they fall.</summary>
    public float Health => Math.Clamp(12 + (Area * 42), 12, 95);

    public Aabb Bounds
    {
        get
        {
            Vector3 half = Vector3.Abs(Right) + Vector3.Abs(Up);
            return new Aabb(Center - half, Center + half);
        }
    }

    /// <summary>Place on the glass, -1 to 1 in both directions.</summary>
    public Vector2 ToPane(Vector3 point) => new(
        Vector3.Dot(point - Center, Right) / Right.LengthSquared(), Vector3.Dot(point - Center, Up) / Up.LengthSquared());

    /// <summary>Where a bullet meets the glass, or null.</summary>
    /// <param name="direction">With a length of 1.</param>
    public (float Distance, Vector2 Place)? Hit(Vector3 from, Vector3 direction, float length)
    {
        float slope = Vector3.Dot(direction, Normal);
        if (MathF.Abs(slope) < 0.02f || (!IsClear && slope > 0))
        {
            return null;
        }

        float distance = Vector3.Dot(Center - from, Normal) / slope;
        if (distance < 0 || distance > length + (IsClear ? 0 : Depth))
        {
            return null;
        }

        Vector2 place = ToPane(from + (direction * distance));
        return MathF.Abs(place.X) <= 1 && MathF.Abs(place.Y) <= 1 ? (distance, place) : null;
    }
}

/// <summary>What is left of the glass of a map. The server decides, clients follow.</summary>
public sealed class PaneField
{
    private readonly PaneStage[] m_Stages;
    private readonly float[] m_Health;

    public PaneField(GameMap map)
    {
        Panes = map.Panes;
        (m_Stages, m_Health) = (new PaneStage[Panes.Count], new float[Panes.Count]);
        Reset();
    }

    public IReadOnlyList<MapPane> Panes { get; }

    /// <summary>Changes whenever many of them change at once.</summary>
    public int Version { get; private set; }

    public PaneStage this[int index] => m_Stages[index];

    public bool IsWhole => Array.TrueForAll(m_Stages, stage => stage == PaneStage.Whole);

    public void Reset()
    {
        for (int i = 0; i < m_Stages.Length; i++)
        {
            (m_Stages[i], m_Health[i]) = (PaneStage.Whole, Panes[i].Health);
        }

        Version++;
    }

    /// <summary>Returns true if there is something new to see: more cracks, or it falls out.</summary>
    public bool Hurt(int index, float points)
    {
        if (points < 1 || m_Stages[index] == PaneStage.Broken)
        {
            return false;
        }

        m_Health[index] -= points;
        m_Stages[index] = m_Health[index] <= 0 ? PaneStage.Broken : PaneStage.Cracked;
        return true;
    }

    /// <summary>For clients.</summary>
    public void Mark(int index, PaneStage stage) => m_Stages[index] = stage;

    /// <summary>Two bits for each sheet, up to the last one that is damaged.</summary>
    public byte[] Describe()
    {
        int last = Array.FindLastIndex(m_Stages, stage => stage != PaneStage.Whole);
        byte[] bits = new byte[(last + 4) / 4];
        for (int i = 0; i <= last; i++)
        {
            bits[i / 4] |= (byte)((int)m_Stages[i] << (i % 4 * 2));
        }

        return bits;
    }

    public void Apply(ReadOnlySpan<byte> bits)
    {
        for (int i = 0; i < m_Stages.Length; i++)
        {
            int value = i / 4 < bits.Length ? (bits[i / 4] >> (i % 4 * 2)) & 3 : 0;
            m_Stages[i] = (PaneStage)Math.Min(value, (int)PaneStage.Broken);
        }

        Version++;
    }
}
