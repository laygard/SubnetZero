using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>What a loose thing has been through: traces of hits, and a new place after it was pushed.</summary>
public sealed partial class DecorPiece
{
    /// <summary>More traces than these are not kept. How damaged it looks as a whole still grows.</summary>
    public const int MaxHits = 8;

    /// <summary>The water lifts something that lies on its side by this much before it has turned completely.</summary>
    private const float TurnInWaterMeters = 0.35f;
    private const float EaseSeconds = 0.9f;

    private readonly List<DecorHit> m_Hits = [];
    private Flight? m_Flight;

    /// <summary>How it lies after it was pushed. Null as long as it stands as the map says.</summary>
    private (Vector3 Position, Quaternion Turn)? m_Lying;

    /// <summary>Where it was when the water took over, and when that was.</summary>
    private (Vector3 Position, Quaternion Turn, double Seconds)? m_Handed;

    /// <summary>Where the map or a script has put it.</summary>
    public Vector3 Home { get; }

    public float HomeYaw { get; }

    /// <summary>The traces on it, the oldest first.</summary>
    public IReadOnlyList<DecorHit> Hits => m_Hits;

    /// <summary>0 for new and 1 for ruined.</summary>
    public float Damage { get; private set; }

    /// <summary>Changes with every new trace and every new degree of damage.</summary>
    public int Wear { get; private set; }

    /// <summary>It falls, slides or rolls at this moment.</summary>
    public bool IsMoving => m_Flight is not null;

    /// <summary>It is not where the map has put it any more.</summary>
    public bool WasPushed => m_Flight is not null || m_Lying is not null || m_Adrift;

    /// <summary>What it has hit and will hit on its way. Empty while it lies still.</summary>
    public IReadOnlyList<TumbleImpact> Impacts => m_Flight?.Path.Impacts ?? [];

    /// <summary>When the way began on which it is, on the clock of the server.</summary>
    public double PushedAt => m_Flight?.Push.Seconds ?? 0;

    /// <summary>What it is now, as others get to know it who come later.</summary>
    public DecorPush? LastPush { get; private set; }

    public Vector3 Velocity { get; private set; }

    internal FloatPlan? HomePlan { get; set; }
    internal DecorPiece? HomeRaft { get; set; }

    private bool m_Adrift;

    /// <summary>Returns true if somebody who looks at it sees a difference.</summary>
    public bool Scar(DecorHit? hit, float damage)
    {
        damage = MathF.Max(Damage, Math.Clamp(MathF.Ceiling(damage * 8) / 8, 0, 1));
        bool marked = hit is not null && m_Hits.Count < MaxHits;
        if (!marked && damage <= Damage)
        {
            return false;
        }

        if (marked)
        {
            m_Hits.Add(hit!.Value);
        }

        Damage = damage;
        Wear++;
        return true;
    }

    /// <summary>From a place on the map to one on the model.</summary>
    public Vector3 ToModel(Vector3 place) => ToLocal(place - Position);

    public Vector3 WayToModel(Vector3 way) => ToLocal(way);

    /// <summary>From a place on the model to one on the map.</summary>
    public Vector3 ToMap(Vector3 place) => Position + Vector3.Transform(place, Rotation);

    public Vector3 WayToMap(Vector3 way) => Vector3.Transform(way, Rotation);

    private void CenterOffset(Quaternion turn, out Vector3 offset)
    {
        offset = Vector3.Transform(new Vector3(0, m_Shape.Max.Y / 2, 0), turn);
    }

    internal void Heal()
    {
        Health = Type.Health;
        if (Damage > 0 || m_Hits.Count > 0)
        {
            m_Hits.Clear();
            Damage = 0;
            Wear++;
        }
    }

    /// <summary>Back to where the map or a script has put it.</summary>
    internal void GoHome()
    {
        (m_Flight, m_Lying, m_Handed, m_Adrift, LastPush, Velocity) = (null, null, null, false, null, Vector3.Zero);
        (Rest, RestYaw, Plan, Raft) = (Home, HomeYaw, HomePlan, HomeRaft);
        MoveTo(Rest, Quaternion.CreateFromAxisAngle(Vector3.UnitY, RestYaw), false);
    }

    internal void Begin(in DecorPush push, TumblePath path)
    {
        m_Flight = new Flight(push, path);
        LastPush = push with { Duration = 0 };
        (m_Handed, m_Adrift) = (null, true);
    }

    /// <summary>Where it is at this moment. Returns true if its way ends now.</summary>
    internal bool Follow(double seconds)
    {
        if (m_Flight is not Flight flight)
        {
            return false;
        }

        float age = (float)Math.Max(0, seconds - flight.Push.Seconds);
        (Vector3 center, Quaternion turn) = flight.At(age);
        CenterOffset(turn, out Vector3 offset);
        MoveTo(center - offset, turn, false);
        Velocity = flight.Path.VelocityAt(age);
        return age >= flight.Push.Duration;
    }

    internal Vector3 Spin(double seconds) => m_Flight is Flight flight ? flight.Path.SpinAt((float)Math.Max(0, seconds - flight.Push.Seconds)) : Vector3.Zero;

    /// <summary>It lies still from now on.</summary>
    /// <param name="ground">Height below it, for something that ends on the water.</param>
    internal void Settle(in DecorPush push, float? ground, double seconds)
    {
        CenterOffset(push.EndTurn, out Vector3 offset);
        MoveTo(push.End - offset, push.EndTurn, false);
        (m_Flight, Velocity, m_Adrift) = (null, Vector3.Zero, true);
        LastPush = push with { Duration = 0 };
        Vector3 side = Vector3.Transform(Vector3.UnitX, Rotation), front = Vector3.Transform(Vector3.UnitZ, Rotation);
        RestYaw = MathF.Abs(side.Y) < 0.7f ? MathF.Atan2(-side.Z, side.X) : MathF.Atan2(front.X, front.Z);
        if (push.Afloat && ground is float floor)
        {
            Rest = push.End with { Y = floor };
            (m_Lying, m_Handed) = (null, (Position, Rotation, seconds));
        }
        else
        {
            Rest = push.End with { Y = push.End.Y - Type.TumbleShape.ReachOf(push.EndTurn, Vector3.UnitY) };
            (m_Lying, m_Handed) = ((Position, Rotation), null);
        }
    }

    /// <summary>Leads from how it lay to how it floats.</summary>
    internal (Vector3 Position, Quaternion Turn) Eased(Vector3 position, Quaternion turn, bool afloat, double seconds)
    {
        if (m_Lying is (Vector3 Position, Quaternion Turn) lying)
        {
            float share = afloat ? Math.Clamp((position.Y - Rest.Y) / TurnInWaterMeters, 0, 1) : 0;
            (position, turn) = Between(lying.Position, lying.Turn, position, turn, share);
        }

        if (m_Handed is (Vector3 from, Quaternion old, double since))
        {
            float share = (float)Math.Clamp((seconds - since) / EaseSeconds, 0, 1);
            m_Handed = share >= 1 ? null : m_Handed;
            (position, turn) = Between(from, old, position, turn, share);
        }

        return (position, turn);
    }

    /// <summary>The middle goes straight, the thing turns about it.</summary>
    private (Vector3 Position, Quaternion Turn) Between(Vector3 first, Quaternion firstTurn, Vector3 second, Quaternion secondTurn, float share)
    {
        share = share * share * (3 - (2 * share));
        CenterOffset(firstTurn, out Vector3 one);
        CenterOffset(secondTurn, out Vector3 two);
        Quaternion turn = Quaternion.Slerp(firstTurn, secondTurn, share);
        CenterOffset(turn, out Vector3 three);
        return (Vector3.Lerp(first + one, second + two, share) - three, turn);
    }
}

/// <summary>A way that everybody calculates alone, bent so that it ends where the server says.</summary>
internal sealed class Flight(DecorPush push, TumblePath path)
{
    private readonly Vector3 m_Missing = push.End - path.End.Center;
    private readonly Quaternion m_Turned = push.EndTurn * Quaternion.Conjugate(path.End.Turn);

    public DecorPush Push { get; } = push;
    public TumblePath Path { get; } = path;

    public (Vector3 Center, Quaternion Turn) At(float seconds)
    {
        if (seconds >= Push.Duration)
        {
            return (Push.End, Push.EndTurn);
        }

        float share = seconds / Push.Duration;
        share *= share;
        (Vector3 center, Quaternion turn) = Path.At(seconds);
        return (center + (m_Missing * share), Quaternion.Normalize(Quaternion.Slerp(Quaternion.Identity, m_Turned, share) * turn));
    }
}

public sealed partial class DecorField
{
    /// <summary>Loose things thinner than this do not hold back what falls.</summary>
    private const float SolidPiece = 0.12f;

    /// <summary>So far around it a falling thing can hit something.</summary>
    private const float SearchMeters = 3;
    private const float FastestMeters = 14;
    private const float FastestSpin = 22;

    private readonly List<int> m_Moving = [];
    private bool m_AnyPushed;

    /// <summary>Numbers of what moves at this moment because of a push.</summary>
    public IReadOnlyList<int> Moving => m_Moving;

    /// <summary>What was hit by a push and is not at home any more, for guests who come late.</summary>
    public IEnumerable<DecorPush> Pushed => m_Pieces.Where(piece => piece.WasPushed && !piece.Gone).Select(piece => piece.LastPush).OfType<DecorPush>();

    /// <summary>
    /// For the server: calculates where a push leads and lets the piece begin its way. Null if it would hardly move.
    /// What stands on the piece stays in the air, see <see cref="LoadOf"/>.
    /// </summary>
    /// <param name="map">With all holes that are in its walls now.</param>
    /// <param name="velocity">Added to what it has already.</param>
    /// <param name="least">Meters it has to move, or the push does not count.</param>
    public (DecorPush Push, TumblePath Path)? Push(int index, GameMap map, Vector3 velocity, Vector3 spin, double seconds, float flood, float least = 0.02f)
    {
        DecorPiece piece = m_Pieces[index];
        if (piece.Gone || piece.Afloat || !piece.Type.CanMove)
        {
            return null;
        }

        if (piece.IsMoving)
        {
            piece.Follow(seconds);
            velocity += piece.Velocity;
            spin += piece.Spin(seconds);
        }

        velocity = DecorPush.Rounded(Limit(velocity, FastestMeters));
        spin = DecorPush.Rounded(Limit(spin, FastestSpin));
        Quaternion before = piece.Rotation;
        bool moved = piece.IsMoving;
        TumblePath path = Fall(index, map, velocity, spin, flood);
        if (!moved && path.Farthest < least && MathF.Abs(Quaternion.Dot(before, path.End.Turn)) > 0.9994f)
        {
            return null;
        }

        var push = new DecorPush(index, seconds, velocity, spin, path.End.Center, DecorPush.Rounded(path.End.Turn), MathF.Max(TumblePath.PoseSeconds, MathF.Round(path.Seconds * DecorPush.DurationUnits) / DecorPush.DurationUnits), path.IsAfloat);
        Begin(push, path);
        foreach (DecorPiece other in m_Pieces)
        {
            other.Load.Remove(piece);
        }

        if (path.RestsOn >= 0)
        {
            m_Pieces[path.RestsOn].Load.Add(piece);
        }

        return (push, path);

        static Vector3 Limit(Vector3 way, float most) => way.LengthSquared() > most * most ? Vector3.Normalize(way) * most : way;
    }

    /// <summary>For clients: does what the server has decided.</summary>
    public void Follow(in DecorPush push, GameMap map, float flood)
    {
        if (push.Index >= m_Pieces.Count)
        {
            return;
        }

        if (push.Duration <= 0)
        {
            PlanFloating(map);
            Settle(push.Index, push, map, double.NegativeInfinity);
            return;
        }

        // It may have been on another way until now.
        m_Pieces[push.Index].Follow(push.Seconds);
        Begin(push, Fall(push.Index, map, push.Velocity, push.Spin, flood));
    }

    /// <summary>Everything that moves is where it belongs at this moment.</summary>
    /// <param name="seconds">On the clock of the server.</param>
    public void Move(double seconds, GameMap map)
    {
        for (int i = m_Moving.Count - 1; i >= 0; i--)
        {
            int index = m_Moving[i];
            DecorPiece piece = m_Pieces[index];
            if (piece.Gone)
            {
                m_Moving.RemoveAt(i);
            }
            else if (piece.Follow(seconds))
            {
                m_Moving.RemoveAt(i);
                Settle(index, piece.LastPush!.Value, map, seconds);
            }

            m_Balls[index] = new Vector4(piece.Center, piece.Radius);
        }
    }

    /// <summary>The windows of vehicles that were pushed go with them.</summary>
    public void Carry(ThingField things, GameMap map)
    {
        int first = m_FromMap - map.Fixtures.Sum(fixture => fixture.Type.Panes?.Count ?? 0);
        int[] starts = new int[map.Fixtures.Count];
        for (int i = 0; i < starts.Length; i++)
        {
            starts[i] = first;
            first += map.Fixtures[i].Type.Panes?.Count ?? 0;
        }

        for (int i = 0; i < things.Count; i++)
        {
            MapThing thing = things[i].Thing;
            if (thing.Fixture < 0 || !things[i].WasPushed)
            {
                continue;
            }

            ThingPose pose = things[i].Pose;
            for (int pane = starts[thing.Fixture]; pane < starts[thing.Fixture] + (map.Fixtures[thing.Fixture].Type.Panes?.Count ?? 0); pane++)
            {
                DecorPiece piece = m_Pieces[pane];
                piece.MoveTo(thing.Place(pose, piece.Home), pose.Turn * Quaternion.CreateFromAxisAngle(Vector3.UnitY, piece.HomeYaw), false);
                m_Balls[pane] = new Vector4(piece.Center, piece.Radius);
            }
        }
    }

    /// <summary>The windows of one vehicle.</summary>
    public IEnumerable<DecorPiece> PanesOf(GameMap map, int fixture) => PaneNumbersOf(map, fixture).Select(number => m_Pieces[number]);

    public IEnumerable<int> PaneNumbersOf(GameMap map, int fixture) =>
        Enumerable.Range(m_FromMap - map.Fixtures.Skip(fixture).Sum(other => other.Type.Panes?.Count ?? 0), map.Fixtures[fixture].Type.Panes?.Count ?? 0);

    /// <summary>What stands on a piece and does not float away on its own.</summary>
    public List<int> LoadOf(int index)
    {
        DecorPiece piece = m_Pieces[index];
        return [.. piece.Load.Where(other => !other.Gone && (!other.Afloat || other.Raft == piece)).Select(other => m_Pieces.IndexOf(other))];
    }

    private void Begin(in DecorPush push, TumblePath path)
    {
        PlanFloating(m_Map);
        m_AnyPushed = true;
        m_Pieces[push.Index].Begin(push, path);
        if (!m_Moving.Contains(push.Index))
        {
            m_Moving.Add(push.Index);
        }
    }

    private void PlanFloating(GameMap map)
    {
        if (map.Water is not null || map.Pools.Count > 0)
        {
            PlanFloating();
        }
    }

    private void Settle(int index, in DecorPush push, GameMap map, double seconds)
    {
        DecorPiece piece = m_Pieces[index];
        m_AnyPushed = true;
        piece.Settle(push, push.Afloat ? GroundBelow(map, push.End) : null, seconds);
        m_Balls[index] = new Vector4(piece.Center, piece.Radius);
        piece.Raft = null;
        piece.Plan = null;
        if (m_Floating is not null && piece.Type.Floats > 0)
        {
            // Without looking at the others, because whoever came late does not know where they were.
            piece.Plan = FloatPlan.Create(piece, m_Map, m_Solid, [], 0);
            if (!m_Floating.Contains(index))
            {
                m_Floating.Add(index);
            }
        }
    }

    private TumblePath Fall(int index, GameMap map, Vector3 velocity, Vector3 spin, float flood)
    {
        TumblePath path = Fall(index, map, velocity, spin, flood, 1.4f);
        // From a high terrace it comes further than usual, to walls nobody has looked for.
        return path.Farthest > ReachOf(m_Pieces[index], velocity, 1.4f) - m_Pieces[index].Radius ? Fall(index, map, velocity, spin, flood, 5) : path;
    }

    private static float ReachOf(DecorPiece piece, Vector3 velocity, float seconds) => piece.Radius + SearchMeters + (new Vector2(velocity.X, velocity.Z).Length() * seconds);

    private TumblePath Fall(int index, GameMap map, Vector3 velocity, Vector3 spin, float flood, float seconds)
    {
        DecorPiece piece = m_Pieces[index];
        TumbleShape shape = piece.Type.TumbleShape;
        Vector3 center = piece.Center;
        float reach = ReachOf(piece, velocity, seconds), high = piece.Radius + 0.5f + MathF.Max(0, velocity.Y * velocity.Y / (2 * Tumble.Gravity));
        var around = new Aabb(center - new Vector3(reach, float.PositiveInfinity, reach), center + new Vector3(reach, high, reach));
        List<TumbleObstacle> solid = [];
        foreach (MapBox box in map.Boxes)
        {
            if (box.Bounds.Overlaps(around))
            {
                solid.Add(TumbleObstacle.Of(box.Bounds));
            }
        }

        for (int i = 0; i < m_Pieces.Count; i++)
        {
            DecorPiece other = m_Pieces[i];
            Vector3 size = other.Type.Extent;
            if (i == index || other.Gone || other.IsMoving || other.Afloat || !other.Type.IsLoose || MathF.Min(size.X, MathF.Min(size.Y, size.Z)) < SolidPiece
                || MathF.Abs(other.Center.X - center.X) > reach || MathF.Abs(other.Center.Z - center.Z) > reach || other.Center.Y > center.Y + high || piece.Load.Contains(other))
            {
                continue;
            }

            var obstacle = new TumbleObstacle(other.Center, size / 2, other.Rotation, i);
            if (!Overlap(obstacle, shape, center, piece.Rotation))
            {
                solid.Add(obstacle);
            }
        }

        IReadOnlyList<MapPool> pools = map.Pools;
        Func<Vector3, float>? water = pools.Count == 0 && float.IsNegativeInfinity(flood) ? null : place =>
        {
            float level = flood;
            foreach (MapPool pool in pools)
            {
                level = place.X > pool.Area.Min.X && place.X < pool.Area.Max.X && place.Z > pool.Area.Min.Z && place.Z < pool.Area.Max.Z && place.Y > pool.Area.Min.Y - 1 ? MathF.Max(level, pool.Level) : level;
            }

            return level;
        };
        return Tumble.Run(shape, center, piece.Rotation, velocity, spin, solid, water, piece.Type.Floats);
    }

    /// <summary>Whether two things are inside of each other already. Then they do not push each other away.</summary>
    private static bool Overlap(in TumbleObstacle one, in TumbleShape shape, Vector3 center, Quaternion turn)
    {
        const float spare = 0.03f;
        Vector3 way = center - one.Center;
        Quaternion back = Quaternion.Conjugate(one.Turn);
        Vector3 local = Vector3.Transform(way, back);
        for (int axis = 0; axis < 3; axis++)
        {
            Vector3 unit = Vector3.Zero;
            unit[axis] = 1;
            Vector3 world = Vector3.Transform(unit, one.Turn);
            if (MathF.Abs(local[axis]) > one.Half[axis] + shape.ReachOf(turn, world) - spare)
            {
                return false;
            }
        }

        return true;
    }

    private static float? GroundBelow(GameMap map, Vector3 point)
    {
        float? highest = null;
        foreach (MapBox box in map.Boxes)
        {
            Aabb bounds = box.Bounds;
            if (point.X >= bounds.Min.X && point.X <= bounds.Max.X && point.Z >= bounds.Min.Z && point.Z <= bounds.Max.Z && bounds.Max.Y < point.Y && !(bounds.Max.Y <= highest))
            {
                highest = bounds.Max.Y;
            }
        }

        return highest;
    }

    /// <summary>One piece is whole again and back at its place.</summary>
    private void ComeBack(int index)
    {
        DecorPiece piece = m_Pieces[index];
        piece.Gone = false;
        piece.Heal();
        if (piece.WasPushed)
        {
            m_Moving.Remove(index);
            piece.GoHome();
            m_Balls[index] = new Vector4(piece.Center, piece.Radius);
            foreach (DecorPiece other in m_Pieces)
            {
                other.Load.Remove(piece);
            }

            Support(piece);
        }
    }

    /// <summary>Everything stands where the map has put it.</summary>
    private void PutBack()
    {
        for (int i = 0; i < m_Pieces.Count; i++)
        {
            if (m_Pieces[i].Type.Outside is not null && m_Pieces[i].Position != m_Pieces[i].Home)
            {
                m_Pieces[i].MoveTo(m_Pieces[i].Home, Quaternion.CreateFromAxisAngle(Vector3.UnitY, m_Pieces[i].HomeYaw), false);
                m_Balls[i] = new Vector4(m_Pieces[i].Center, m_Pieces[i].Radius);
            }
        }

        if (!m_AnyPushed)
        {
            return;
        }

        m_AnyPushed = false;
        m_Moving.Clear();
        for (int i = 0; i < m_Pieces.Count; i++)
        {
            DecorPiece piece = m_Pieces[i];
            piece.Load.Clear();
            if (piece.WasPushed)
            {
                piece.GoHome();
                m_Balls[i] = new Vector4(piece.Center, piece.Radius);
                if (piece.Plan is null && piece.Raft is null)
                {
                    m_Floating?.Remove(i);
                }
            }
        }

        foreach (DecorPiece piece in m_Pieces)
        {
            Support(piece);
        }
    }
}
