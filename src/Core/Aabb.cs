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

    /// <summary>Distances along the ray where it enters and leaves the box, or null if it misses. Both are at least 0.</summary>
    public (float Near, float Far)? Intersect(Vector3 origin, Vector3 direction)
    {
        float near = 0f;
        float far = float.MaxValue;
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

        return (near, far);
    }
}
