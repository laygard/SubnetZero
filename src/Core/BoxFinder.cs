using System;
using System.Collections.Generic;
using System.Linq;

namespace SubnetZero.Core;

/// <summary>
/// The boxes of a map sorted by square, for many questions in a row. Gives the same answers as <see cref="GameMap.IsFree"/>,
/// which looks at every box each time.
/// </summary>
internal sealed class BoxFinder
{
    private const float Square = 2;
    private const int MostSquares = 10_000;

    private readonly Dictionary<(int, int), List<Aabb>> m_Squares = [];

    // Larger than any map needs: sorting these in would take longer than asking them every time.
    private readonly List<Aabb> m_Everywhere = [];

    public BoxFinder(GameMap map)
    {
        foreach (Aabb box in map.Boxes.Select(box => box.Bounds))
        {
            (int minX, int maxX, int minZ, int maxZ) = SquaresOf(box);
            if (((double)maxX - minX + 1) * ((double)maxZ - minZ + 1) > MostSquares)
            {
                m_Everywhere.Add(box);
                continue;
            }

            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    if (!m_Squares.TryGetValue((x, z), out List<Aabb>? boxes))
                    {
                        m_Squares[(x, z)] = boxes = [];
                    }

                    boxes.Add(box);
                }
            }
        }
    }

    public bool IsFree(in Aabb bounds)
    {
        if (!IsFree(m_Everywhere, bounds))
        {
            return false;
        }

        (int minX, int maxX, int minZ, int maxZ) = SquaresOf(bounds);
        for (int x = minX; x <= maxX; x++)
        {
            for (int z = minZ; z <= maxZ; z++)
            {
                if (m_Squares.TryGetValue((x, z), out List<Aabb>? boxes) && !IsFree(boxes, bounds))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool IsFree(List<Aabb> boxes, in Aabb bounds)
    {
        foreach (Aabb box in boxes)
        {
            if (box.Overlaps(bounds))
            {
                return false;
            }
        }

        return true;
    }

    private static (int MinX, int MaxX, int MinZ, int MaxZ) SquaresOf(in Aabb box) =>
        ((int)MathF.Floor(box.Min.X / Square), (int)MathF.Floor(box.Max.X / Square), (int)MathF.Floor(box.Min.Z / Square), (int)MathF.Floor(box.Max.Z / Square));
}
