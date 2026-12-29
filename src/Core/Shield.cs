using System;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>Turns a weapon of slot 1 into a shield. It is held in front of the body, or hangs on the back while something else is in the hands.</summary>
public sealed record ShieldInfo
{
    /// <summary>Nobody is protected completely: this much above the ground stays free.</summary>
    private const float LowestEdge = 0.2f;

    /// <summary>How much damage it takes before it breaks.</summary>
    public required int Health { get; init; }

    // Meters. The plate always reaches down by its height from the upper edge.
    public float Width { get; init; } = 0.56f;
    public float Height { get; init; } = 1.05f;

    /// <summary>Upper edge above the ground with the eyes behind the window, while standing.</summary>
    public float RaisedTop { get; init; } = 1.82f;

    /// <summary>Upper edge when it is lowered. The head is free then.</summary>
    public float LoweredTop { get; init; } = 1.32f;

    /// <summary>How far in front of the body, or behind it.</summary>
    public float Distance { get; init; } = 0.45f;

    /// <summary>Whether it also stops bullets while it hangs on the back.</summary>
    public bool CoversBack { get; init; } = true;

    /// <summary>Factor for the speed with the shield on the back. In the hands the usual values of the weapon count.</summary>
    public float CarriedSpeed { get; init; } = 0.94f;

    /// <summary>Share of an explosion in front of it that wears it out. The player is hurt as always.</summary>
    public float ExplosionWear { get; init; } = 0.5f;

    public bool IsValid => this is
    {
        Health: >= 1 and <= short.MaxValue, Width: > 0 and <= 2, Height: > 0 and <= 2.5f, RaisedTop: > 0 and <= 3, LoweredTop: > 0 and <= 3, Distance: >= 0.3f and <= 1.5f,
        CarriedSpeed: > 0 and <= 2, ExplosionWear: >= 0 and <= 10,
    };

    /// <summary>Where it is at one moment.</summary>
    /// <param name="raised">0 to 1, only counts in the hands.</param>
    public ShieldCover Cover(bool inHands, float raised, bool crouching)
    {
        float top = inHands ? LoweredTop + ((RaisedTop - LoweredTop) * Math.Clamp(raised, 0, 1)) : (RaisedTop + LoweredTop) / 2;
        top -= crouching ? PlayerState.StandingHeight - PlayerState.CrouchingHeight : 0;
        return new ShieldCover(Width, Math.Max(LowestEdge, top - Height), top, Distance, !inHands);
    }
}

/// <summary>The place of a shield, measured from the feet of the one who carries it.</summary>
/// <param name="Width">0 if there is none.</param>
public readonly record struct ShieldCover(float Width, float Bottom, float Top, float Distance, bool OnBack)
{
    /// <summary>Almost along the plate a bullet passes by.</summary>
    private const float FlattestHit = 0.05f;

    public bool Exists => Width > 0;

    /// <summary>Distance to the point where a line meets the outer side, or null. From behind nothing is stopped.</summary>
    public float? Intersect(Vector3 feet, float yaw, Vector3 origin, Vector3 direction)
    {
        if (!Exists)
        {
            return null;
        }

        Vector3 normal = PlayerState.DirectionFromAngles(yaw, 0) * (OnBack ? -1 : 1);
        float against = -Vector3.Dot(direction, normal);
        if (against < FlattestHit)
        {
            return null;
        }

        Vector3 middle = feet + (normal * Distance);
        float distance = Vector3.Dot(origin - middle, normal) / against;
        Vector3 hit = origin + (direction * distance) - middle;
        bool inside = distance >= 0 && hit.Y >= Bottom && hit.Y <= Top && MathF.Abs((hit.X * normal.Z) - (hit.Z * normal.X)) <= Width / 2;
        return inside ? distance : null;
    }
}
