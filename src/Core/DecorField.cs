using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;

namespace SubnetZero.Core;

/// <summary>One thing on the map during a match.</summary>
public sealed class DecorPiece
{
    private readonly float m_Sine;
    private readonly float m_Cosine;
    private readonly Aabb m_Shape;

    internal DecorPiece(DecorInfo type, Vector3 position, float yaw, float sink = 0)
    {
        (Type, Position, Yaw, Sink, Health) = (type, position, yaw, sink, type.Health);
        (m_Sine, m_Cosine) = MathF.SinCos(yaw);
        Vector3 size = type.Extent;
        m_Shape = new Aabb(new Vector3(-size.X / 2, 0, -size.Z / 2), new Vector3(size.X / 2, size.Y, size.Z / 2));
        Center = position + new Vector3(0, size.Y / 2, 0);
        Radius = size.Length() / 2;
    }

    public DecorInfo Type { get; }
    public Vector3 Position { get; }
    public float Yaw { get; }

    /// <summary>How much lower it is drawn. See <see cref="MapDecor.Sink"/>.</summary>
    public float Sink { get; }

    public Vector3 Center { get; }

    /// <summary>Of the ball around the whole thing.</summary>
    public float Radius { get; }

    /// <summary>Broken or taken away.</summary>
    public bool Gone { get; internal set; }

    /// <summary>What stands on it.</summary>
    public IReadOnlyList<DecorPiece> Carried => Load;

    /// <summary>
    /// Where somebody has to see it from the outside. A window is a little inside of the collision of its vehicle.
    /// </summary>
    public Vector3 SeenAt => Type.Outside is Vector3 way ? Center + (DecorInfo.Turn(way, Yaw) * PaneDepth) : Center;

    /// <summary>A window is at most this far inside of the collision of its vehicle.</summary>
    public const float PaneDepth = 0.4f;

    internal float Health { get; set; }
    internal List<DecorPiece> Load { get; } = [];

    /// <summary>Distance to the point where a ray enters the thing, 0 if it starts inside, or null if it misses.</summary>
    public float? Intersect(Vector3 origin, Vector3 direction, float margin = 0)
    {
        var grown = new Aabb(m_Shape.Min - new Vector3(margin), m_Shape.Max + new Vector3(margin));
        return grown.Intersect(ToLocal(origin - Position), ToLocal(direction))?.Near;
    }

    /// <summary>Whether a point is above or below the thing, seen from the top.</summary>
    internal bool Covers(Vector3 point)
    {
        Vector3 local = ToLocal(point - Position);
        return local.X > m_Shape.Min.X && local.X < m_Shape.Max.X && local.Z > m_Shape.Min.Z && local.Z < m_Shape.Max.Z;
    }

    private Vector3 ToLocal(Vector3 way) => new((way.X * m_Cosine) - (way.Z * m_Sine), way.Y, (way.X * m_Sine) + (way.Z * m_Cosine));
}

/// <summary>
/// The loose decoration of a map and what is left of it. The pieces of the map come first, then those added by scripts.
/// Server and clients number them in the same way, so only numbers have to travel over the network.
/// Pieces never stop players: only the real ones could do that, so whoever is disguised as one would be found by walking against everything.
/// They do not stop bullets either, so that the clients can predict shots without knowing what is broken already.
/// </summary>
public sealed class DecorField
{
    public const int MaxPieces = 1000;

    /// <summary>Gap between two things that still counts as standing on each other.</summary>
    private const float Touching = 0.04f;

    private readonly List<DecorPiece> m_Pieces = [];

    /// <summary>Middle and radius of every piece, close together in memory, because every bullet looks at all of them.</summary>
    private readonly List<Vector4> m_Balls = [];
    private readonly int m_FromMap;

    public DecorField(GameMap map, IReadOnlyList<DecorInfo> types)
    {
        Dictionary<string, DecorInfo> known = types.ToDictionary(type => type.Id);
        m_Pieces.AddRange(map.Decor.Select(entry => new DecorPiece(known[entry.Type], entry.Position, entry.Yaw, entry.Sink)));
        m_FromMap = m_Pieces.Count;
        foreach (DecorPiece piece in m_Pieces)
        {
            m_Balls.Add(new Vector4(piece.Center, piece.Radius));
            Support(piece);
        }
    }

    public int Count => m_Pieces.Count;

    /// <summary>Changes whenever something disappears or comes back.</summary>
    public int Version { get; private set; }

    /// <summary>What does not belong to the map.</summary>
    public IEnumerable<DecorPiece> Added => m_Pieces.Skip(m_FromMap);

    public DecorPiece this[int index] => m_Pieces[index];

    /// <summary>Everything is back in its place, and what was added is gone.</summary>
    public void Reset()
    {
        for (int i = m_FromMap; i < m_Pieces.Count; i++)
        {
            foreach (DecorPiece piece in m_Pieces)
            {
                piece.Load.Remove(m_Pieces[i]);
            }
        }

        m_Pieces.RemoveRange(m_FromMap, m_Pieces.Count - m_FromMap);
        m_Balls.RemoveRange(m_FromMap, m_Balls.Count - m_FromMap);
        foreach (DecorPiece piece in m_Pieces)
        {
            (piece.Gone, piece.Health) = (false, piece.Type.Health);
        }

        Version++;
    }

    /// <summary>Returns the number of the new piece, or null if there are too many.</summary>
    public int? Add(DecorInfo type, Vector3 position, float yaw)
    {
        if (m_Pieces.Count >= MaxPieces)
        {
            return null;
        }

        var piece = new DecorPiece(type, position, yaw);
        m_Pieces.Add(piece);
        m_Balls.Add(new Vector4(piece.Center, piece.Radius));
        Support(piece);
        Version++;
        return m_Pieces.Count - 1;
    }

    /// <summary>Returns true if this was too much for the piece. It is still there then.</summary>
    public bool Hurt(int index, float damage) => !m_Pieces[index].Gone && (m_Pieces[index].Health -= damage) <= 0;

    /// <summary>Takes away a piece together with everything that stands on it. Returns the numbers, beginning at the bottom.</summary>
    public List<int> Take(int index)
    {
        var taken = new List<int>();
        var open = new Queue<DecorPiece>([m_Pieces[index]]);
        while (open.TryDequeue(out DecorPiece? piece))
        {
            if (!piece.Gone)
            {
                piece.Gone = true;
                taken.Add(m_Pieces.IndexOf(piece));
                piece.Load.ForEach(open.Enqueue);
            }
        }

        Version += taken.Count > 0 ? 1 : 0;
        return taken;
    }

    public void Restore(int index)
    {
        DecorPiece piece = m_Pieces[index];
        (piece.Gone, piece.Health) = (false, piece.Type.Health);
        Version++;
    }

    /// <summary>All pieces that are still there on a way, the nearest first.</summary>
    /// <param name="direction">With a length of 1.</param>
    /// <param name="margin">Meters by which the pieces are larger than they look, for those who do not aim exactly.</param>
    public List<(float Distance, int Index)> FindAlong(Vector3 origin, Vector3 direction, float length, float margin = 0)
    {
        List<(float Distance, int Index)> found = [];
        ReadOnlySpan<Vector4> balls = CollectionsMarshal.AsSpan(m_Balls);
        for (int i = 0; i < balls.Length; i++)
        {
            // The ball around the piece rules out nearly everything at once.
            Vector3 way = balls[i].AsVector3() - origin;
            float ahead = Vector3.Dot(way, direction);
            float reach = balls[i].W + (margin * 2);
            if (way.LengthSquared() - (ahead * ahead) <= reach * reach && ahead >= -reach && ahead <= length + reach
                && !m_Pieces[i].Gone && m_Pieces[i].Intersect(origin, direction, margin) is float distance && distance <= length)
            {
                found.Add((distance, i));
            }
        }

        found.Sort();
        return found;
    }

    /// <summary>One bit for each piece that is gone. Empty if everything is there.</summary>
    public byte[] DescribeGone()
    {
        int last = m_Pieces.FindLastIndex(piece => piece.Gone);
        byte[] bits = new byte[(last + 8) / 8];
        for (int i = 0; i <= last; i++)
        {
            bits[i / 8] |= (byte)(m_Pieces[i].Gone ? 1 << (i % 8) : 0);
        }

        return bits;
    }

    public void ApplyGone(ReadOnlySpan<byte> bits)
    {
        for (int i = 0; i < m_Pieces.Count; i++)
        {
            m_Pieces[i].Gone = i / 8 < bits.Length && (bits[i / 8] & (1 << (i % 8))) != 0;
        }

        Version++;
    }

    /// <summary>For clients: only this one piece, the server names the others itself.</summary>
    public void MarkGone(int index)
    {
        m_Pieces[index].Gone = true;
        Version++;
    }

    private void Support(DecorPiece piece)
    {
        DecorPiece? below = m_Pieces.Find(other => other != piece
            && MathF.Abs(other.Position.Y + other.Type.Extent.Y - piece.Position.Y) < Touching && other.Covers(piece.Position));
        below?.Load.Add(piece);
    }
}
