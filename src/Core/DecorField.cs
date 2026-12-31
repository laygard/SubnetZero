using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;

namespace SubnetZero.Core;

/// <summary>One thing on the map during a match.</summary>
public sealed partial class DecorPiece
{
    private readonly Aabb m_Shape;
    private Quaternion m_Back;

    internal DecorPiece(DecorInfo type, Vector3 position, float yaw, float sink = 0)
    {
        (Type, Rest, RestYaw, Sink, Health) = (type, position, yaw, sink, type.Health);
        (Home, HomeYaw) = (position, yaw);
        Vector3 size = type.Extent;
        m_Shape = new Aabb(new Vector3(-size.X / 2, 0, -size.Z / 2), new Vector3(size.X / 2, size.Y, size.Z / 2));
        Radius = size.Length() / 2;
        MoveTo(position, Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw), false);
    }

    public DecorInfo Type { get; }

    /// <summary>Where it stands when no water moves it.</summary>
    public Vector3 Rest { get; private set; }

    public float RestYaw { get; private set; }

    /// <summary>The middle of its lower side at this moment.</summary>
    public Vector3 Position { get; private set; }

    /// <summary>Turns directions of the model into those of the map.</summary>
    public Quaternion Rotation { get; private set; }

    /// <summary>Whether it moves with the water at this moment.</summary>
    public bool Afloat { get; private set; }

    /// <summary>The direction of its front, seen from the top.</summary>
    public float Yaw
    {
        get
        {
            if (!Afloat)
            {
                return RestYaw;
            }

            Vector3 side = Vector3.Transform(Vector3.UnitX, Rotation), front = Vector3.Transform(Vector3.UnitZ, Rotation);
            return MathF.Abs(side.Y) < 0.7f ? MathF.Atan2(-side.Z, side.X) : MathF.Atan2(front.X, front.Z);
        }
    }

    /// <summary>How much lower it is drawn. See <see cref="MapDecor.Sink"/>.</summary>
    public float Sink { get; }

    public Vector3 Center { get; private set; }

    /// <summary>Of the ball around the whole thing.</summary>
    public float Radius { get; }

    /// <summary>Broken or taken away.</summary>
    public bool Gone { get; internal set; }

    /// <summary>What stands on it.</summary>
    public IReadOnlyList<DecorPiece> Carried => Load;

    /// <summary>
    /// Where somebody has to see it from the outside. A window is a little inside of the collision of its vehicle.
    /// </summary>
    public Vector3 SeenAt => Type.Outside is Vector3 way ? Center + (Vector3.Transform(way, Rotation) * PaneDepth) : Center;

    /// <summary>A window is at most this far inside of the collision of its vehicle.</summary>
    public const float PaneDepth = 0.4f;

    /// <summary>Damage it still survives. Clients do not know it.</summary>
    public float Health { get; internal set; }
    internal List<DecorPiece> Load { get; } = [];

    /// <summary>What it floats on, if it does not float by itself.</summary>
    internal DecorPiece? Raft { get; set; }

    internal FloatPlan? Plan { get; set; }

    /// <summary>The space it takes at its place.</summary>
    internal Aabb RestBounds
    {
        get
        {
            (float sine, float cosine) = MathF.SinCos(RestYaw);
            Vector3 half = m_Shape.Max with { Y = 0 };
            var wide = new Vector3((MathF.Abs(cosine) * half.X) + (MathF.Abs(sine) * half.Z), 0, (MathF.Abs(sine) * half.X) + (MathF.Abs(cosine) * half.Z));
            return new Aabb(Rest - wide, Rest + wide + new Vector3(0, m_Shape.Max.Y, 0));
        }
    }

    internal void MoveTo(Vector3 position, Quaternion rotation, bool afloat)
    {
        (Position, Rotation, Afloat) = (position, rotation, afloat);
        m_Back = Quaternion.Conjugate(rotation);
        Center = position + Vector3.Transform(new Vector3(0, m_Shape.Max.Y / 2, 0), rotation);
    }

    /// <summary>Distance to the point where a ray enters the thing, 0 if it starts inside, or null if it misses.</summary>
    public float? Intersect(Vector3 origin, Vector3 direction, float margin = 0)
    {
        var grown = new Aabb(m_Shape.Min - new Vector3(margin), m_Shape.Max + new Vector3(margin));
        return grown.Intersect(ToLocal(origin - Position), ToLocal(direction))?.Near;
    }

    /// <summary>Whether a point is above or below the thing at its place, seen from the top.</summary>
    internal bool Covers(Vector3 point)
    {
        Vector3 local = Vector3.Transform(point - Rest, Quaternion.CreateFromAxisAngle(Vector3.UnitY, -RestYaw));
        return local.X > m_Shape.Min.X && local.X < m_Shape.Max.X && local.Z > m_Shape.Min.Z && local.Z < m_Shape.Max.Z;
    }

    private Vector3 ToLocal(Vector3 way) => Vector3.Transform(way, m_Back);
}

/// <summary>
/// The loose decoration of a map and what is left of it. The pieces of the map come first, then those added by scripts.
/// Server and clients number them in the same way, so only numbers have to travel over the network.
/// Pieces never stop players: only the real ones could do that, so whoever is disguised as one would be found by walking against everything.
/// They do not stop bullets either, so that the clients can predict shots without knowing what is broken already.
/// </summary>
public sealed partial class DecorField
{
    public const int MaxPieces = 1000;

    /// <summary>Gap between two things that still counts as standing on each other.</summary>
    private const float Touching = 0.04f;

    private readonly List<DecorPiece> m_Pieces = [];

    /// <summary>Middle and radius of every piece, close together in memory, because every bullet looks at all of them.</summary>
    private readonly List<Vector4> m_Balls = [];
    private readonly int m_FromMap;
    private readonly GameMap m_Map;

    /// <summary>Everything that water can move, what carries something before its load. Null until there is water the first time.</summary>
    private List<int>? m_Floating;
    private readonly List<FloatPlan> m_Plans = [];
    private List<Aabb> m_Solid = [];

    public DecorField(GameMap map, IReadOnlyList<DecorInfo> types)
    {
        m_Map = map;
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

        m_Floating?.RemoveAll(index => index >= m_FromMap);
        m_Plans.RemoveAll(plan => m_Pieces.FindIndex(piece => piece.Plan == plan) >= m_FromMap);
        m_Pieces.RemoveRange(m_FromMap, m_Pieces.Count - m_FromMap);
        m_Balls.RemoveRange(m_FromMap, m_Balls.Count - m_FromMap);
        foreach (DecorPiece piece in m_Pieces)
        {
            piece.Gone = false;
            piece.Heal();
        }

        PutBack();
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
        if (m_Floating is not null)
        {
            LetFloat(m_Pieces.Count - 1);
        }

        Version++;
        return m_Pieces.Count - 1;
    }

    /// <summary>Returns true if this was too much for the piece. It is still there then.</summary>
    public bool Hurt(int index, float damage) => !m_Pieces[index].Gone && (m_Pieces[index].Health -= damage) <= 0;

    /// <summary>Takes away a piece together with everything that stands on it. Returns the numbers, beginning at the bottom.</summary>
    /// <param name="alone">Leaves what stands on it. Somebody has to let it fall then.</param>
    public List<int> Take(int index, bool alone = false)
    {
        var taken = new List<int>();
        var open = new Queue<DecorPiece>([m_Pieces[index]]);
        while (open.TryDequeue(out DecorPiece? piece))
        {
            if (!piece.Gone)
            {
                piece.Gone = true;
                taken.Add(m_Pieces.IndexOf(piece));
                foreach (DecorPiece other in alone ? [] : piece.Load)
                {
                    // What has floated away does not stand on it any more.
                    if (!other.Afloat || other.Raft == piece)
                    {
                        open.Enqueue(other);
                    }
                }
            }
        }

        Version += taken.Count > 0 ? 1 : 0;
        return taken;
    }

    public void Restore(int index)
    {
        ComeBack(index);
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
            bool gone = i / 8 < bits.Length && (bits[i / 8] & (1 << (i % 8))) != 0;
            if (!gone && m_Pieces[i].Gone)
            {
                ComeBack(i);
            }

            m_Pieces[i].Gone = gone;
        }

        Version++;
    }

    /// <summary>For clients: only this one piece, the server names the others itself.</summary>
    public void MarkGone(int index)
    {
        m_Pieces[index].Gone = true;
        Version++;
    }

    /// <summary>Whether water can ever move something here.</summary>
    public bool HasWater => m_Map.Water is not null || m_Map.Pools.Count > 0;

    /// <summary>Numbers of the pieces that water can move. Empty before the first call of <see cref="Float"/>.</summary>
    public IReadOnlyList<int> Floating => m_Floating ?? (IReadOnlyList<int>)[];

    /// <summary>
    /// Moves everything that floats to where it is at this moment. Server and clients do it with the same numbers.
    /// </summary>
    /// <param name="flood">Height of the rising water, or negative infinity.</param>
    /// <param name="seconds">Since the server was started. Decides where things drift.</param>
    /// <param name="still">For modes in which a moving thing would tell who is real: only basins carry things, and those never move.</param>
    public void Float(float flood, double seconds, bool still = false)
    {
        if (!HasWater)
        {
            return;
        }

        PlanFloating();
        foreach (int index in m_Floating)
        {
            DecorPiece piece = m_Pieces[index];
            if (piece.IsMoving)
            {
                continue;
            }

            if (piece.Plan is FloatPlan plan)
            {
                (Vector3 position, Quaternion turn, bool afloat) = plan.At(still ? float.NegativeInfinity : flood, seconds, still);
                (position, turn) = piece.Eased(position, turn, afloat, seconds);
                piece.MoveTo(position, turn, afloat);
            }
            else if (piece.Raft is DecorPiece raft)
            {
                Quaternion change = raft.Rotation * Quaternion.CreateFromAxisAngle(Vector3.UnitY, -raft.RestYaw);
                piece.MoveTo(raft.Position + Vector3.Transform(piece.Rest - raft.Rest, change), change * Quaternion.CreateFromAxisAngle(Vector3.UnitY, piece.RestYaw), raft.Afloat);
            }

            m_Balls[index] = new Vector4(piece.Center, piece.Radius);
        }
    }

    /// <summary>Decides once for the whole map how things float. It has to happen while everything is still at its first place.</summary>
    [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(m_Floating))]
    private void PlanFloating()
    {
        if (m_Floating is null)
        {
            m_Floating = [];
            m_Solid = [.. m_Map.Original.Boxes.Select(box => box.Bounds)];
            // The largest ones choose their place first.
            int[] order = [.. Enumerable.Range(0, m_FromMap).OrderByDescending(index => m_Pieces[index].Radius).ThenBy(index => index)];
            HashSet<DecorPiece> carried = [];
            foreach (DecorPiece piece in m_Pieces.Take(m_FromMap).Where(CanFloat))
            {
                Collect(piece, carried);
            }

            m_Solid.AddRange(m_Pieces.Take(m_FromMap).Where(piece => piece.Type.IsLoose && !CanFloat(piece) && !carried.Contains(piece)
                && MathF.Min(piece.Type.Extent.X, MathF.Min(piece.Type.Extent.Y, piece.Type.Extent.Z)) > SolidMeters).Select(piece => piece.RestBounds));
            foreach (int index in order.Where(index => !carried.Contains(m_Pieces[index])))
            {
                LetFloat(index);
            }

            for (int i = m_FromMap; i < m_Pieces.Count; i++)
            {
                LetFloat(i);
            }
        }
    }

    /// <summary>Thinner things do not hold back what floats.</summary>
    private const float SolidMeters = 0.25f;

    /// <summary>Something that sinks can ride on a raft of at least twice its size.</summary>
    private const float HeavyShare = 0.5f;

    private bool CanFloat(DecorPiece piece)
    {
        return piece.Type.Floats > 0 && !piece.Load.Any(load => IsFromMap(load) && load.Type.Floats <= 0 && Volume(load) > Volume(piece) * HeavyShare);

        static float Volume(DecorPiece piece) => piece.Type.Extent.X * piece.Type.Extent.Y * piece.Type.Extent.Z;
    }

    private bool IsFromMap(DecorPiece piece) => m_Pieces.IndexOf(piece) < m_FromMap;

    private static void Collect(DecorPiece piece, HashSet<DecorPiece> carried)
    {
        foreach (DecorPiece load in piece.Load.Where(carried.Add))
        {
            Collect(load, carried);
        }
    }

    /// <summary>Decides how a piece moves, together with everything on it.</summary>
    private void LetFloat(int index)
    {
        DecorPiece piece = m_Pieces[index];
        DecorPiece? below = index < m_FromMap ? null : m_Pieces.Find(other => other.Load.Contains(piece));
        if (below is not null && (below.Plan is not null || below.Raft is not null))
        {
            Ride(piece, below);
        }
        else if (CanFloat(piece))
        {
            float top = piece.Rest.Y + piece.Type.Extent.Y;
            piece.HomePlan = piece.Plan = FloatPlan.Create(piece, m_Map, m_Solid, m_Plans, MathF.Max(0, Top(piece) - top));
            m_Plans.Add(piece.Plan);
            m_Floating!.Add(index);
            foreach (DecorPiece load in piece.Load.Where(IsFromMap))
            {
                Ride(load, piece);
            }
        }

        float Top(DecorPiece one) => one.Load.Where(IsFromMap).Select(Top).Append(one.Rest.Y + one.Type.Extent.Y).Max();
    }

    private void Ride(DecorPiece piece, DecorPiece raft)
    {
        piece.HomeRaft = piece.Raft = raft;
        m_Floating!.Add(m_Pieces.IndexOf(piece));
        foreach (DecorPiece load in piece.Load.Where(IsFromMap))
        {
            Ride(load, piece);
        }
    }

    private void Support(DecorPiece piece)
    {
        DecorPiece? below = m_Pieces.Find(other => other != piece
            && MathF.Abs(other.Rest.Y + other.Type.Extent.Y - piece.Rest.Y) < Touching && other.Covers(piece.Rest));
        below?.Load.Add(piece);
    }
}
