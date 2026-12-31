using System;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>
/// Something stiff that is held at one place and comes to rest again after a push: a lamp on its chain, the field of a fence.
/// It tilts to two sides, in radians.
/// </summary>
/// <param name="pace">Radians per second of the free swing.</param>
/// <param name="damping">Share of the swing that is lost per second.</param>
/// <param name="limit">Largest tilt.</param>
public sealed class Swing(float pace, float damping, float limit)
{
    /// <summary>A long picture must not make it swing up.</summary>
    private const float LongestStep = 1 / 120f;
    private const float Rest = 0.0008f;
    private Vector2 m_Speed;

    public Vector2 Tilt { get; private set; }

    /// <summary>Where it comes to rest. A picture on its nail does not hang straight again.</summary>
    public Vector2 Home { get; set; }

    public bool IsResting { get; private set; } = true;

    /// <summary>How far a chain of this length swings per second.</summary>
    public static float PaceOf(float meters) => MathF.Sqrt(9.81f / MathF.Max(0.1f, meters));

    /// <param name="tilt">How far it would swing from rest without damping.</param>
    public void Push(Vector2 tilt)
    {
        m_Speed += tilt * pace;
        IsResting = false;
    }

    public void Step(float seconds)
    {
        // Nothing swings that long, and after a break there is nothing left to be seen.
        for (float left = Math.Min(seconds, 1); left > 0 && !IsResting; left -= LongestStep)
        {
            float step = Math.Min(left, LongestStep);
            m_Speed -= (((Tilt - Home) * pace * pace) + (m_Speed * damping)) * step;
            Tilt += m_Speed * step;
            if (Tilt.Length() > limit)
            {
                Tilt = Vector2.Normalize(Tilt) * limit;
                m_Speed *= 0.5f;
            }

            if ((Tilt - Home).Length() < Rest && m_Speed.Length() < Rest * pace)
            {
                (Tilt, m_Speed, IsResting) = (Home, Vector2.Zero, true);
            }
        }
    }

    /// <summary>Back to how it was at first.</summary>
    public void Stop() => (Tilt, Home, m_Speed, IsResting) = (Vector2.Zero, Vector2.Zero, Vector2.Zero, true);
}
