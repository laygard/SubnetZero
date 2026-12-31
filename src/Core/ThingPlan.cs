using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>What an explosion does to one large thing.</summary>
public readonly record struct ThingPush(int Index, Vector3 Velocity, Vector3 Spin);

/// <summary>
/// Finds out where pushed things end before anybody sees them move. A thing only goes where it does not close a way: whatever could be
/// reached before can still be reached, nobody can get into a place without getting out again, and nothing lies on a starting point.
/// </summary>
/// <param name="Ways">What moves, in this order.</param>
/// <param name="Map">When everything has arrived.</param>
/// <param name="Grid">The ways of the bots on it, or null if nobody asked for them.</param>
/// <param name="Refused">What would have closed a way even with the weakest push. It stays where it is.</param>
public sealed record ThingPlan(IReadOnlyList<(ThingPush Push, TumblePath Path, Quaternion EndTurn)> Ways, IReadOnlyList<ThingPlace> Ends, GameMap Map, NavGrid? Grid, IReadOnlyList<int> Refused)
{
    /// <summary>What is tried one after another if a push leads to a bad place: how strong it is, and by how much it is turned aside.</summary>
    private static readonly (float Share, float Turn)[] m_Tries = [(1, 0), (1, 0.8f), (1, -0.8f), (0.7f, 0), (1, 1.6f), (1, -1.6f), (0.7f, 2.6f), (0.7f, -2.6f), (0.4f, 0), (0.2f, 0)];

    private const int AtOnce = 3;

    /// <summary>Something that stands with its back to a wall goes along it instead, or comes back from it.</summary>
    private static readonly float[] m_Turns = [0.6f, -0.6f, 1.1f, -1.1f, 1.6f, -1.6f, 2.3f, -2.3f, MathF.PI];

    /// <summary>A push of at least this many meters per second should be seen, so it has to lead this far.</summary>
    private const float SeenSpeed = 1.6f, SeenMeters = 1.2f;

    /// <summary>So many places of half a meter may get out of reach. Those are on top of things or behind them.</summary>
    private const int MostLost = 24;

    /// <summary>Less than this is not worth it.</summary>
    private const float LeastMeters = 0.03f;

    /// <summary>Works on copies only, so it can run in the background.</summary>
    /// <param name="map">With all holes, wherever its things are.</param>
    /// <param name="ends">Where the things are, or will be if they are on their way.</param>
    /// <param name="before">The ways on the whole map. Without them only the starting points count.</param>
    public static ThingPlan Make(GameMap map, IReadOnlyList<ThingPlace> ends, IReadOnlyList<ThingPush> pushes, NavGrid? before, float flood)
    {
        ThingPlace[] places = [.. map.Things.Select((_, index) => index < ends.Count ? ends[index] : new ThingPlace(ThingWhere.Home))];
        List<int> refused = [];
        pushes = [.. pushes.Select(push => Freed(map, places, push, flood))];
        // Nearly always everything is fine at once, and the ways of the bots are only searched a single time.
        if (Try(map, places, pushes, before, flood) is ThingPlan all)
        {
            return all;
        }

        ThingPlan plan = new([], places, map.WithPlaces(places), null, []);
        foreach (ThingPush push in pushes)
        {
            ThingPlan? next = null;
            IReadOnlyList<ThingPlace> now = plan.Ends;
            for (int first = 0; next is null && first < m_Tries.Length; first += AtOnce)
            {
                // Everybody waits for it to fly, so a few are calculated at once. The first good one counts, whichever is ready first.
                next = m_Tries.Skip(first).Take(AtOnce).AsParallel().AsOrdered().WithDegreeOfParallelism(AtOnce)
                    .Select(one => Try(map, now, [Turned(push, one.Turn, one.Share)], before, flood)).ToList().Find(found => found is not null);
            }

            if (next is null)
            {
                refused.Add(push.Index);
            }
            else if (next.Ways.Count > 0)
            {
                plan = next with { Ways = [.. plan.Ways.Where(way => !next.Ways.Any(other => other.Push.Index == way.Push.Index)), .. next.Ways] };
            }
        }

        return plan with { Refused = refused };
    }

    private static ThingPush Turned(ThingPush push, float turn, float share)
    {
        Quaternion aside = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn);
        return push with { Velocity = Vector3.Transform(push.Velocity, aside) * share, Spin = Vector3.Transform(push.Spin, aside) * share };
    }

    /// <summary>The same push, or one in another direction if a wall is in its way. Only finds the way of this one thing, which is quick.</summary>
    private static ThingPush Freed(GameMap map, IReadOnlyList<ThingPlace> ends, ThingPush push, float flood)
    {
        if (push.Velocity.Length() < SeenSpeed)
        {
            return push;
        }

        (ThingPush best, float farthest) = (push, MetersOf(push));
        foreach (float turn in m_Turns)
        {
            if (farthest >= SeenMeters)
            {
                break;
            }

            ThingPush other = Turned(push, turn, 1);
            float meters = MetersOf(other);
            (best, farthest) = meters > farthest + 0.2f ? (other, meters) : (best, farthest);
        }

        return best;

        float MetersOf(ThingPush way)
        {
            Vector3 start = ends[way.Index].Where == ThingWhere.Moved ? ends[way.Index].Pose.Center : map.Things[way.Index].Pivot;
            TumblePath path = ThingField.Fall(map, ends, way.Index, DecorPush.Rounded(way.Velocity), DecorPush.Rounded(way.Spin), flood);
            return path.IsLost ? 0 : Vector3.Distance(start, path.End.Center);
        }
    }

    private static ThingPlan? Try(GameMap map, IReadOnlyList<ThingPlace> ends, IReadOnlyList<ThingPush> pushes, NavGrid? before, float flood)
    {
        ThingPlace[] places = [.. ends];
        List<(ThingPush, TumblePath, Quaternion)> ways = [];
        Queue<ThingPush> open = new(pushes.OrderBy(push => places[push.Index].Where == ThingWhere.Moved ? places[push.Index].Pose.Center.Y : map.Things[push.Index].Pivot.Y).Select(push =>
            push with { Velocity = DecorPush.Rounded(push.Velocity), Spin = DecorPush.Rounded(push.Spin) }));
        HashSet<int> done = [];
        while (open.TryDequeue(out ThingPush push))
        {
            if (!done.Add(push.Index))
            {
                continue;
            }

            MapThing thing = map.Things[push.Index];
            int[] load = [.. ThingField.LoadOf(map, places, push.Index)];
            TumblePath path = ThingField.Fall(map, places, push.Index, push.Velocity, push.Spin, flood);
            if (path.IsLost || (thing.Boxes.Count > 0 && map.IsOutside(path.End.Center) && !map.IsOutside(thing.Pivot)))
            {
                return null;
            }

            if (path.Farthest < LeastMeters)
            {
                continue;
            }

            Quaternion turn = DecorPush.Rounded(path.End.Turn);
            places[push.Index] = new ThingPlace(ThingWhere.Moved, new ThingPose(path.End.Center, turn));
            ways.Add((push, path, turn));
            foreach (int other in load)
            {
                // It loses its support. A little of the push goes along, or it would fall like in a lift.
                if (!pushes.Any(entry => entry.Index == other))
                {
                    open.Enqueue(new ThingPush(other, DecorPush.Rounded(push.Velocity * 0.4f), DecorPush.Rounded(push.Spin * 0.2f)));
                }
            }
        }

        GameMap after = map.WithPlaces(places);
        if (ways.Count == 0)
        {
            return new ThingPlan(ways, places, after, null, []);
        }

        foreach (SpawnPoint spawn in map.Spawns)
        {
            Aabb body = PlayerState.BoundsAt(spawn.Position + new Vector3(0, 0.02f, 0), PlayerState.StandingHeight);
            if (!after.IsFree(body) && map.Original.IsFree(body))
            {
                return null;
            }
        }

        if (before is null || !ways.Exists(way => map.Things[way.Item1.Index].Boxes.Count > 0))
        {
            return new ThingPlan(ways, places, after, null, []);
        }

        var grid = new NavGrid(after);
        (int lost, int traps) = grid.CompareWith(before);
        return lost > MostLost || traps > 0 ? null : new ThingPlan(ways, places, after, grid, []);
    }
}
