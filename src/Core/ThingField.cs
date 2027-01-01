using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>How badly a vehicle is damaged.</summary>
public enum VehicleStage
{
    Whole,
    Damaged,
    Smoking,
    Burning,
    BurntOut,
}

/// <summary>One large thing during a match.</summary>
public sealed class ThingPiece
{
    /// <summary>More traces than these are not kept.</summary>
    public const int MaxHits = 12;

    private readonly List<DecorHit> m_Hits = [];
    private Flight? m_Flight;

    internal ThingPiece(MapThing thing) => (Thing, Pose, End) = (thing, thing.Home, new ThingPlace(ThingWhere.Home, thing.Home));

    public MapThing Thing { get; }

    /// <summary>Where it is at this moment.</summary>
    public ThingPose Pose { get; private set; }

    /// <summary>Where it lies, or where it will end if it is on its way.</summary>
    public ThingPlace End { get; private set; }

    public bool IsMoving => m_Flight is not null;

    public bool WasPushed => End.Where != ThingWhere.Home;

    /// <summary>What it hits on its way. Empty while it lies still.</summary>
    public IReadOnlyList<TumbleImpact> Impacts => m_Flight?.Path.Impacts ?? [];

    /// <summary>When the way began on which it is, on the clock of the server.</summary>
    public double PushedAt => m_Flight?.Push.Seconds ?? 0;

    /// <summary>For guests who come late.</summary>
    public DecorPush? LastPush { get; private set; }

    /// <summary>Dents and soot as seen from its place at home, the oldest first.</summary>
    public IReadOnlyList<DecorHit> Hits => m_Hits;

    /// <summary>One bit for each wheel without air, in the order of <see cref="WheelInfo.Of"/>.</summary>
    public byte FlatTires { get; private set; }

    /// <summary>So long a vehicle burns until nothing is left of it that could burn.</summary>
    public const double BurnSeconds = 16;

    /// <summary>From this share of its damage on, smoke comes out of its engine.</summary>
    public const float SmokesFrom = 0.5f;

    /// <summary>Everybody gets to know the damage in so many steps.</summary>
    private const int DamageSteps = 20;

    /// <summary>What bullets and explosions have done to a vehicle so far, from 0 to 1. At 1 it burns.</summary>
    public float Damage { get; private set; }

    /// <summary>When it caught fire, on the clock of the server.</summary>
    public double? BurnsFrom { get; private set; }

    /// <summary>0 before it burns, 1 as soon as it has burnt out.</summary>
    public float BurntAt(double seconds) => BurnsFrom is double from ? (float)Math.Clamp((seconds - from) / BurnSeconds, 0, 1) : 0;

    public VehicleStage StageAt(double seconds) =>
        BurnsFrom is not null ? BurntAt(seconds) < 1 ? VehicleStage.Burning : VehicleStage.BurntOut
        : Damage >= SmokesFrom ? VehicleStage.Smoking : Damage > 0 || Hits.Count > 0 || FlatTires != 0 ? VehicleStage.Damaged : VehicleStage.Whole;

    /// <summary>For the server. Returns true if the others should hear about it.</summary>
    public bool Harm(float share, double seconds)
    {
        if (BurnsFrom is not null || share <= 0)
        {
            return false;
        }

        int before = (int)(Damage * DamageSteps);
        Damage = MathF.Min(1, Damage + share);
        if (Damage >= 1)
        {
            BurnsFrom = seconds;
        }

        bool changed = (int)(Damage * DamageSteps) != before;
        Wear += changed ? 1 : 0;
        return changed;
    }

    /// <summary>For clients: what the server has said.</summary>
    public void Wears(float damage, double? burnsFrom)
    {
        (Damage, BurnsFrom) = (damage, burnsFrom);
        Wear++;
    }

    /// <summary>Changes with everything one can see on it.</summary>
    public int Wear { get; private set; }

    public ThingPlace Now => IsMoving ? new ThingPlace(ThingWhere.Away) : End;

    /// <summary>Returns false if nothing changes for somebody who looks at it.</summary>
    public bool Scar(DecorHit? hit, byte flatTires)
    {
        bool marked = hit is not null && m_Hits.Count < MaxHits, flat = (flatTires | FlatTires) != FlatTires;
        if (!marked && !flat)
        {
            return false;
        }

        if (marked)
        {
            m_Hits.Add(hit!.Value);
        }

        FlatTires |= flatTires;
        Wear++;
        return true;
    }

    internal void Begin(in DecorPush push, TumblePath path)
    {
        m_Flight = new Flight(push, path);
        LastPush = push with { Duration = 0 };
        End = new ThingPlace(ThingWhere.Moved, new ThingPose(push.End, push.EndTurn));
    }

    internal void Lie(in DecorPush push)
    {
        m_Flight = null;
        LastPush = push with { Duration = 0 };
        End = new ThingPlace(ThingWhere.Moved, new ThingPose(push.End, push.EndTurn));
        Pose = End.Pose;
    }

    /// <summary>Returns true if its way ends now.</summary>
    internal bool Follow(double seconds)
    {
        if (m_Flight is not Flight flight)
        {
            return false;
        }

        float age = (float)Math.Max(0, seconds - flight.Push.Seconds);
        (Vector3 center, Quaternion turn) = flight.At(age);
        Pose = new ThingPose(center, turn);
        if (age < flight.Push.Duration)
        {
            return false;
        }

        m_Flight = null;
        return true;
    }

    internal void GoHome()
    {
        (m_Flight, LastPush, Pose, End, FlatTires, Damage, BurnsFrom) = (null, null, Thing.Home, new ThingPlace(ThingWhere.Home, Thing.Home), 0, 0, null);
        m_Hits.Clear();
        Wear++;
    }
}

/// <summary>
/// The large things of a map and where they are. The server decides where each of them ends and says it once; everybody calculates the way
/// on their own, like for the loose things in <see cref="DecorField"/>.
/// </summary>
public sealed class ThingField
{
    private const float SearchMeters = 3;

    /// <summary>What reaches deeper than this into a thing before it moves does not hold it back.</summary>
    private const float BuriedMeters = 0.12f;

    private readonly List<ThingPiece> m_Pieces;

    public ThingField(GameMap map) => m_Pieces = [.. map.Things.Select(thing => new ThingPiece(thing))];

    public int Count => m_Pieces.Count;

    public ThingPiece this[int index] => m_Pieces[index];

    /// <summary>For the collision at this moment.</summary>
    public IReadOnlyList<ThingPlace> Places => [.. m_Pieces.Select(piece => piece.Now)];

    /// <summary>As if everything had arrived already.</summary>
    public IReadOnlyList<ThingPlace> Ends => [.. m_Pieces.Select(piece => piece.End)];

    public bool AnyMoving => m_Pieces.Exists(piece => piece.IsMoving);

    /// <summary>For clients: does what the server has decided.</summary>
    /// <param name="map">With all holes that are in its walls now.</param>
    public void Follow(in DecorPush push, GameMap map, float flood)
    {
        if (push.Index < 0 || push.Index >= m_Pieces.Count)
        {
            return;
        }

        if (push.Duration <= 0)
        {
            m_Pieces[push.Index].Lie(push);
            return;
        }

        Begin(push, Fall(map, Ends, push.Index, push.Velocity, push.Spin, flood));
    }

    public void Begin(in DecorPush push, TumblePath path) => m_Pieces[push.Index].Begin(push, path);

    /// <summary>Everything is where it belongs at this moment. Returns what has arrived.</summary>
    /// <param name="seconds">On the clock of the server.</param>
    public List<int> Move(double seconds)
    {
        List<int> arrived = [];
        for (int i = 0; i < m_Pieces.Count; i++)
        {
            if (m_Pieces[i].Follow(seconds))
            {
                arrived.Add(i);
            }
        }

        return arrived;
    }

    public void Reset() => m_Pieces.ForEach(piece => piece.GoHome());

    /// <summary>Calculates the way of one thing. Never changes anything, so any thread may use it.</summary>
    /// <param name="ends">Where all things are or will be.</param>
    public static TumblePath Fall(GameMap map, IReadOnlyList<ThingPlace> ends, int index, Vector3 velocity, Vector3 spin, float flood)
    {
        MapThing thing = map.Things[index];
        ThingPose start = index < ends.Count && ends[index].Where != ThingWhere.Home ? ends[index].Pose : thing.Home;
        // Everything else is as solid as it will be in the end, whoever calculates it and whenever that is.
        List<ThingPlace> places = [.. ends];
        while (places.Count < map.Things.Count)
        {
            places.Add(new ThingPlace(ThingWhere.Home));
        }

        // What stands on it loses its support and falls next. Until then it must not hold down what is below.
        Queue<int> stack = new([index]);
        while (stack.TryDequeue(out int lower))
        {
            int[] load = [.. LoadOf(map, places, lower)];
            places[lower] = new ThingPlace(ThingWhere.Away);
            foreach (int upper in load)
            {
                if (places[upper].Where != ThingWhere.Away)
                {
                    stack.Enqueue(upper);
                }
            }
        }

        TumbleShape shape = thing.Shape;
        float radius = shape.Size.Length() / 2, reach = radius + SearchMeters + (new Vector2(velocity.X, velocity.Z).Length() * 1.6f), high = radius + 0.5f + MathF.Max(0, velocity.Y * velocity.Y / (2 * Tumble.Gravity));
        var around = new Aabb(start.Center - new Vector3(reach, float.PositiveInfinity, reach), start.Center + new Vector3(reach, high, reach));
        Vector3 reaches = new(shape.ReachOf(start.Turn, Vector3.UnitX), shape.ReachOf(start.Turn, -Vector3.UnitY), shape.ReachOf(start.Turn, Vector3.UnitZ));
        List<TumbleObstacle> solid = [];
        foreach (MapBox box in map.WithPlaces(places).Boxes)
        {
            if (box.Bounds.Overlaps(around) && !Buries(box.Bounds))
            {
                solid.Add(TumbleObstacle.Of(box.Bounds));
            }
        }

        if (thing.Kind is ThingKind.Fence or ThingKind.Foot)
        {
            // The floor of a map ends at its border, and behind that it stands on what is only drawn.
            solid.Add(TumbleObstacle.Of(new Aabb(new Vector3(-500, thing.Bounds.Min.Y - 2, -500), new Vector3(500, thing.Bounds.Min.Y - 0.02f, 500))));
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
        return Tumble.Run(shape, start.Center, start.Turn, velocity, spin, solid, water);

        // It stands in there from the beginning, for example in a wall right beside it.
        bool Buries(in Aabb box)
        {
            Vector3 low = start.Center - (reaches * new Vector3(1, 1, 1)), top = start.Center + (reaches with { Y = shape.ReachOf(start.Turn, Vector3.UnitY) });
            Vector3 depth = Vector3.Min(box.Max - low, top - box.Min);
            return MathF.Min(depth.X, MathF.Min(depth.Y, depth.Z)) > BuriedMeters;
        }
    }

    /// <summary>What stands on a thing, by number.</summary>
    public static IEnumerable<int> LoadOf(GameMap map, IReadOnlyList<ThingPlace> ends, int index)
    {
        (Vector3 low, Vector3 top) = SpaceOf(index);
        for (int i = 0; i < map.Things.Count; i++)
        {
            (Vector3 otherLow, Vector3 otherTop) = SpaceOf(i);
            if (i != index && MathF.Abs(otherLow.Y - top.Y) < 0.08f && otherLow.X < top.X && otherTop.X > low.X && otherLow.Z < top.Z && otherTop.Z > low.Z)
            {
                yield return i;
            }
        }

        (Vector3 Low, Vector3 Top) SpaceOf(int number)
        {
            Aabb space = SpaceAt(map.Things[number], ends[number]);
            return (space.Min, space.Max);
        }
    }

    /// <summary>The straight box around a thing, wherever it is.</summary>
    public static Aabb SpaceAt(MapThing thing, in ThingPlace place)
    {
        if (place.Where != ThingWhere.Moved)
        {
            return thing.Bounds;
        }

        Vector3 low = new(float.MaxValue), top = new(float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = thing.Place(place.Pose, new Vector3((i & 1) == 0 ? thing.Bounds.Min.X : thing.Bounds.Max.X, (i & 2) == 0 ? thing.Bounds.Min.Y : thing.Bounds.Max.Y, (i & 4) == 0 ? thing.Bounds.Min.Z : thing.Bounds.Max.Z));
            (low, top) = (Vector3.Min(low, corner), Vector3.Max(top, corner));
        }

        return new Aabb(low, top);
    }

    /// <summary>Distance to where a ray meets the thing, 0 if it starts inside, or null.</summary>
    public static float? Intersect(MapThing thing, in ThingPose pose, Vector3 origin, Vector3 direction) =>
        thing.Bounds.Intersect(thing.Back(pose, origin), Vector3.Transform(direction, Quaternion.Conjugate(pose.Turn)))?.Near;
}

/// <summary>One wheel of a vehicle, as seen from its place at home.</summary>
public readonly record struct WheelInfo(Vector3 Center, float Radius, float Width)
{
    public const int Most = 8;

    /// <summary>Finds the wheels among the solid parts: blocks that stand on the ground, narrow and as high as they are long.</summary>
    /// <param name="type">Everything is seen from the origin of its model.</param>
    public static List<WheelInfo> Of(DecorInfo type) =>
        [.. (type.Solids ?? []).Where(part => part.Build == BoxBuild.Block && MathF.Abs(part.Center[1] - (part.Size[1] / 2)) < 0.03f && part.Size[0] < part.Size[2] && part.Size[1] is > 0.3f and < 1.4f && MathF.Abs((part.Size[2] / part.Size[1]) - 0.92f) < 0.08f)
            .Take(Most).Select(part => new WheelInfo(new Vector3(part.Center[0], part.Center[1], part.Center[2]), part.Size[1] / 2, part.Size[0]))];
}
