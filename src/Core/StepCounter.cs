using System;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>What is below a player.</summary>
public enum Footing
{
    Air,
    Ground,

    /// <summary>Water that slows down. Even slow steps are heard in it.</summary>
    Deep,

    /// <summary>No ground needed, the water carries.</summary>
    Swims,
}

/// <summary>Counts the way of one player and says when a foot touches the ground.</summary>
public sealed class StepCounter
{
    /// <summary>Slower players are silent: walking with Shift and crouching.</summary>
    private const float AudibleSpeed = 3.2f;
    private const float AudibleSpeedInWater = 1.4f;
    private const float StepLength = 2.1f;
    private const float StepLengthInWater = 1.5f;

    /// <summary>Smaller drops are stairs and curbs.</summary>
    private const float SmallestFall = 0.45f;

    /// <summary>After this time without ground it was a jump and not the edge of a stair.</summary>
    private const float ShortAir = 0.1f;

    // The first step of somebody who starts to run comes soon.
    private float m_Way = StepLength * 0.6f;
    private float m_Air;
    private float? m_Top;

    /// <summary>A new life begins somewhere else.</summary>
    public void Reset()
    {
        m_Way = StepLength * 0.6f;
        m_Air = 0;
        m_Top = null;
    }

    /// <summary>Says if there is a step to hear, and how many meters somebody has fallen who lands right now, otherwise 0.</summary>
    public (bool Step, float Fall) Move(Vector3 from, Vector3 to, bool crouching, float delta, Footing footing)
    {
        float distance = new Vector2(to.X - from.X, to.Z - from.Z).Length();
        // Longer ways are a new start.
        if (distance >= 1 || MathF.Abs(to.Y - from.Y) >= 2)
        {
            Reset();
            return (false, 0);
        }

        if (footing == Footing.Air)
        {
            m_Air += delta;
            m_Top = MathF.Max(m_Top ?? from.Y, to.Y);
        }
        else
        {
            float fall = (m_Top ?? to.Y) - to.Y;
            m_Air = 0;
            m_Top = null;
            if (fall >= SmallestFall)
            {
                // Both feet are down, the next step takes a moment.
                m_Way = 0;
                return (false, fall);
            }
        }

        bool deep = footing == Footing.Deep;
        if (footing == Footing.Swims || m_Air > ShortAir)
        {
            return (false, 0);
        }

        if (crouching || distance / MathF.Max(delta, 0.0001f) < (deep ? AudibleSpeedInWater : AudibleSpeed))
        {
            m_Way = StepLength * 0.6f;
            return (false, 0);
        }

        m_Way += distance;
        float length = deep ? StepLengthInWater : StepLength;
        if (m_Way < length)
        {
            return (false, 0);
        }

        m_Way %= length;
        return (true, 0);
    }
}
