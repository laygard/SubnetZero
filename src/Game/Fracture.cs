using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SubnetZero.Game;

/// <summary>What a side of a broken piece was before.</summary>
internal enum FractureSide
{
    /// <summary>The outside of the wall, with its paint.</summary>
    Skin,

    /// <summary>A side that the piece always had, for example where mortar held a brick.</summary>
    Old,

    /// <summary>It broke here.</summary>
    Fresh,
}

/// <summary>
/// A solid piece without dents. It begins as a box, and every plane that cuts it leaves a new side. That is how real
/// rubble looks: some sides are still flat and painted, the others are broken in all directions.
/// </summary>
internal sealed class Fracture
{
    private readonly List<(List<Vector3> Points, Vector3 Normal, FractureSide Side)> m_Sides = [];

    /// <param name="size">Length of all edges. The skin is in front and behind, along Z.</param>
    /// <param name="skins">0, 1 or 2 sides with paint.</param>
    public Fracture(Vector3 size, int skins = 0)
    {
        Vector3 half = size / 2;
        for (int axis = 0; axis < 3; axis++)
        {
            foreach (int sign in new[] { -1, 1 })
            {
                Vector3 normal = Vector3.Zero, one = Vector3.Zero, two = Vector3.Zero;
                (normal[axis], one[(axis + 1) % 3], two[(axis + 2) % 3]) = (sign, 1, 1);
                Vector3 middle = normal * half;
                (one, two) = (one * half, two * half);
                bool skin = axis == 2 && (skins == 2 || (skins == 1 && sign == 1));
                m_Sides.Add(([middle - one - two, middle + one - two, middle + one + two, middle - one + two], normal, skin ? FractureSide.Skin : FractureSide.Old));
            }
        }
    }

    public IEnumerable<Vector3> Corners => m_Sides.SelectMany(side => side.Points);

    /// <summary>Takes away everything beyond the plane.</summary>
    public void Cut(Vector3 normal, float distance)
    {
        normal = normal.Normalized();
        if (!Corners.Any(point => normal.Dot(point) < distance - 0.002f))
        {
            return;
        }

        List<Vector3> rim = [];
        for (int i = m_Sides.Count - 1; i >= 0; i--)
        {
            (List<Vector3> points, Vector3 facing, FractureSide kind) = m_Sides[i];
            List<Vector3> left = [];
            for (int j = 0; j < points.Count; j++)
            {
                Vector3 a = points[j], b = points[(j + 1) % points.Count];
                float above = normal.Dot(a) - distance, next = normal.Dot(b) - distance;
                if (above <= 0)
                {
                    left.Add(a);
                }

                if (above <= 0 != next <= 0)
                {
                    Vector3 cut = a.Lerp(b, above / (above - next));
                    left.Add(cut);
                    rim.Add(cut);
                }
            }

            if (left.Count < 3)
            {
                m_Sides.RemoveAt(i);
            }
            else
            {
                m_Sides[i] = (left, facing, kind);
            }
        }

        if (rim.Count < 3)
        {
            return;
        }

        Vector3 middle = rim.Aggregate(Vector3.Zero, (sum, point) => sum + point) / rim.Count;
        Vector3 one = normal.Cross(Mathf.Abs(normal.Y) > 0.8f ? Vector3.Right : Vector3.Up).Normalized(), two = normal.Cross(one);
        List<Vector3> face = [];
        foreach (Vector3 point in rim.OrderBy(point => Mathf.Atan2((point - middle).Dot(two), (point - middle).Dot(one))))
        {
            // Two sides share every cut.
            if (face.Count == 0 || (face[^1].DistanceSquaredTo(point) > 1e-9f && face[0].DistanceSquaredTo(point) > 1e-9f))
            {
                face.Add(point);
            }
        }

        if (face.Count >= 3)
        {
            m_Sides.Add((face, normal, FractureSide.Fresh));
        }
    }

    /// <summary>All triangles. With roughness every side gets small bumps, and neighbours still fit together.</summary>
    public IEnumerable<(Vector3 A, Vector3 B, Vector3 C, Vector3 Normal, FractureSide Side)> Triangles(float roughness, Vector3 seed)
    {
        foreach ((List<Vector3> points, Vector3 normal, FractureSide side) in m_Sides)
        {
            if (roughness <= 0)
            {
                for (int i = 1; i + 1 < points.Count; i++)
                {
                    yield return (points[0], points[i], points[i + 1], normal, side);
                }

                continue;
            }

            Vector3 middle = points.Aggregate(Vector3.Zero, (sum, point) => sum + point) / points.Count;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 a = points[i], b = points[(i + 1) % points.Count];
                Vector3 ab = Rough((a + b) / 2), am = Rough((a + middle) / 2), bm = Rough((b + middle) / 2);
                (Vector3 first, Vector3 second, Vector3 third) = (Rough(a), Rough(b), Rough(middle));
                yield return (first, ab, am, normal, side);
                yield return (ab, second, bm, normal, side);
                yield return (ab, bm, am, normal, side);
                yield return (am, bm, third, normal, side);
            }
        }

        Vector3 Rough(Vector3 point)
        {
            Vector3 place = (point * 23) + seed;
            return point + (new Vector3(Noise(place), Noise(place + new Vector3(31.7f, 0, 0)), Noise(place + new Vector3(0, 57.3f, 0))) * roughness);
        }
    }

    /// <summary>Soft noise from -1 to 1, the same for the same place on every computer.</summary>
    public static float Noise(Vector3 place)
    {
        int x = Mathf.FloorToInt(place.X), y = Mathf.FloorToInt(place.Y), z = Mathf.FloorToInt(place.Z);
        float fx = Soft(place.X - x), fy = Soft(place.Y - y), fz = Soft(place.Z - z);
        float Row(int up, int deep) => Mathf.Lerp(Dice(x, y + up, z + deep), Dice(x + 1, y + up, z + deep), fx);
        return Mathf.Lerp(Mathf.Lerp(Row(0, 0), Row(1, 0), fy), Mathf.Lerp(Row(0, 1), Row(1, 1), fy), fz);

        static float Soft(float share) => share * share * (3 - (2 * share));

        static float Dice(int x, int y, int z)
        {
            uint hash = unchecked(((uint)x * 73856093) ^ ((uint)y * 19349663) ^ ((uint)z * 83492791));
            hash = unchecked((hash ^ (hash >> 13)) * 1274126177);
            return ((hash ^ (hash >> 16)) & 0xffff) / 32767.5f - 1;
        }
    }

    /// <summary>Sharp ridges and flat hollows from 0 to 1, like a break in stone.</summary>
    public static float Ridges(Vector3 place) => 1 - Mathf.Abs(Noise(place) + (0.35f * Noise(place * 2.3f)));
}
