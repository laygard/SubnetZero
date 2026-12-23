using System;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>Axis-aligned box.</summary>
public readonly record struct Aabb(Vector3 Min, Vector3 Max)
{
    public bool Overlaps(in Aabb other) =>
        Min.X < other.Max.X && Max.X > other.Min.X &&
        Min.Y < other.Max.Y && Max.Y > other.Min.Y &&
        Min.Z < other.Max.Z && Max.Z > other.Min.Z;

    /// <summary>Distance along the ray to the entry point, or null if the ray misses within <paramref name="maxDistance"/>.</summary>
    public float? Raycast(Vector3 origin, Vector3 direction, float maxDistance)
    {
        float near = 0f;
        float far = maxDistance;
        for (int axis = 0; axis < 3; axis++)
        {
            float start = origin[axis];
            float step = direction[axis];
            if (MathF.Abs(step) < 1e-8f)
            {
                if (start < Min[axis] || start > Max[axis])
                {
                    return null;
                }

                continue;
            }

            float first = (Min[axis] - start) / step;
            float second = (Max[axis] - start) / step;
            near = MathF.Max(near, MathF.Min(first, second));
            far = MathF.Min(far, MathF.Max(first, second));
            if (near > far)
            {
                return null;
            }
        }

        return near;
    }
}
