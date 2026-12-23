using System;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>Where something that hurts comes from, as an angle that the person who was hit can be shown.</summary>
public static class HitDirection
{
    /// <summary>Closer than this, for example in the middle of a fire, there is no direction.</summary>
    public const float MinDistance = 0.35f;

    /// <summary>The yaw a player would need to look at the source. Null if it is right above, below or inside of the player.</summary>
    public static float? Bearing(Vector3 victim, Vector3? source)
    {
        if (source is not Vector3 place)
        {
            return null;
        }

        Vector3 way = place - victim;
        return new Vector2(way.X, way.Z).Length() < MinDistance ? null : MathF.Atan2(-way.X, -way.Z);
    }

    /// <summary>Angle on the screen, clockwise from straight ahead: a quarter turn is to the right, half a turn is behind.</summary>
    public static float OnScreen(float bearing, float viewYaw) => MathF.IEEERemainder(viewYaw - bearing, MathF.Tau);
}
