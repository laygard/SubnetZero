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
    /// <summary>Shares of a push that are tried one after another if the full one leads to a bad place.</summary>
    private static readonly float[] m_Shares = [1, 0.65f, 0.4f, 0.2f];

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
        // Nearly always everything is fine at once, and the ways of the bots are only searched a single time.
        if (Try(map, places, pushes, 1, before, flood) is ThingPlan all)
        {
            return all;
        }

        ThingPlan plan = new([], places, map.WithPlaces(places), null, []);
        foreach (ThingPush push in pushes)
        {
            ThingPlan? next = null;
            foreach (float share in m_Shares)
            {
                next = Try(map, plan.Ends, [push], share, before, flood);
                if (next is not null)
                {
                    break;
                }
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

    private static ThingPlan? Try(GameMap map, IReadOnlyList<ThingPlace> ends, IReadOnlyList<ThingPush> pushes, float share, NavGrid? before, float flood)
    {
        ThingPlace[] places = [.. ends];
        List<(ThingPush, TumblePath, Quaternion)> ways = [];
        Queue<ThingPush> open = new(pushes.OrderBy(push => places[push.Index].Where == ThingWhere.Moved ? places[push.Index].Pose.Center.Y : map.Things[push.Index].Pivot.Y).Select(push =>
            push with { Velocity = DecorPush.Rounded(push.Velocity * share), Spin = DecorPush.Rounded(push.Spin * share) }));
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
