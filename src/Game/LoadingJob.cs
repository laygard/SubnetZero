using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace SubnetZero.Game;

public enum LoadStep
{
    /// <summary>A good moment for the next picture, if there is no time left for more.</summary>
    Next,

    /// <summary>Nothing to do before the next picture.</summary>
    Wait,
}

/// <summary>
/// Long work in the main thread, cut into small steps, so that the picture goes on in between.
/// The progress only counts what is really finished.
/// </summary>
public sealed class LoadingJob : IDisposable
{
    /// <summary>At 60 pictures per second about half of the time stays for drawing.</summary>
    private const double MillisecondsPerFrame = 7;

    private readonly IEnumerator<LoadStep> m_Steps;
    private double m_Planned;
    private double m_Done; private int m_N;

    public LoadingJob(Func<LoadingJob, IEnumerable<LoadStep>> steps) => m_Steps = steps(this).GetEnumerator();

    /// <summary>0 to 1. Never goes back.</summary>
    public float Progress { get; private set; }

    /// <summary>Announces work before it begins. As much as possible at once, because the progress waits while the plan grows.</summary>
    public void Plan(double weight) => m_Planned += weight;

    public void Finish(double weight)
    {
        m_Done += weight;
        Progress = Math.Max(Progress, m_Planned <= 0 ? 0 : (float)Math.Min(1, m_Done / m_Planned));
    }

    /// <summary>Goes on for a moment. True if everything is finished.</summary>
    public bool Advance()
    {
        long start = Stopwatch.GetTimestamp();
        long t0 = start;
        while (m_Steps.MoveNext())
        {
            double ms = Stopwatch.GetElapsedTime(t0).TotalMilliseconds; if (ms > 12) Godot.GD.Print($"SLOW {m_N} {ms:0} at {Progress:0.000}"); m_N++; t0 = Stopwatch.GetTimestamp();
            if (m_Steps.Current == LoadStep.Wait || Stopwatch.GetElapsedTime(start).TotalMilliseconds >= MillisecondsPerFrame)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Ends the work, also in the middle of it.</summary>
    public void Dispose() => m_Steps.Dispose();
}
