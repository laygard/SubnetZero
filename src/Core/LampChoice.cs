using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>
/// Which lamps of rooms throw shadows. The engine draws everything around such a lamp once more in six directions as soon as somebody
/// moves there, also for lamps behind walls. So only the few that matter for the place of the camera may do that.
/// </summary>
public static class LampChoice
{
    /// <summary>Farther away nobody notices whether a chair has a shadow.</summary>
    public const float Reach = 12;

    /// <summary>A lamp behind a wall counts as if it was that much farther away.</summary>
    private const float Hidden = 8;

    /// <summary>A lamp that already has shadows keeps them until another one is clearly nearer.</summary>
    private const float Kept = 2.5f;

    /// <summary>So long a lamp keeps its shadows in any case, or they would come and go behind every pillar.</summary>
    public const float LeastSeconds = 2.5f;

    /// <summary>Whoever is outside only sees shadows right behind a door or a window.</summary>
    private const float ReachFromOutside = 5;
    private const float HighestCeiling = 9;

    /// <param name="map">Its walls hide lamps.</param>
    /// <param name="lamps">All lamps of the rooms.</param>
    /// <param name="eye">Place of the camera.</param>
    /// <param name="current">Indices of the lamps that have shadows now.</param>
    /// <param name="most">How many may have some at the same time.</param>
    /// <param name="isFresh">Whether one of the current lamps has had its shadows for less than <see cref="LeastSeconds"/>.</param>
    /// <returns>Indices, the most important one first.</returns>
    public static List<int> Near(GameMap map, IReadOnlyList<Vector3> lamps, Vector3 eye, IReadOnlyCollection<int> current, int most, Func<int, bool>? isFresh = null)
    {
        List<(int Index, float Distance)> near = [];
        float reach = map.FirstHit(eye, Vector3.UnitY, HighestCeiling) is null ? ReachFromOutside : Reach;
        for (int i = 0; i < lamps.Count && most > 0; i++)
        {
            Vector3 way = lamps[i] - eye;
            if (current.Contains(i) && isFresh?.Invoke(i) == true && way.Length() < Reach + Kept)
            {
                near.Add((i, way.Length() - Reach - Kept));
                continue;
            }

            float distance = way.Length() - (current.Contains(i) ? Kept : 0);
            if (distance >= reach)
            {
                continue;
            }

            // The end of the way is left out, a lamp may hang inside of the box of a beam.
            bool isHidden = !map.IsFreeLine(eye, way * 0.95f);
            distance += isHidden ? Hidden : 0;
            // Of what is hidden, only the same floor counts.
            if (distance < reach && (!isHidden || way.Y > 0))
            {
                near.Add((i, distance));
            }
        }

        return [.. near.OrderBy(lamp => lamp.Distance).Take(Math.Max(0, most)).Select(lamp => lamp.Index)];
    }
}
