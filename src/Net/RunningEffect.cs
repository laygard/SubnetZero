using System;
using System.Diagnostics;

namespace SubnetZero.Net;

/// <summary>An effect on the own player.</summary>
/// <param name="Began">Time stamp of this computer.</param>
public sealed record RunningEffect(EffectMessage Effect, long Began)
{
    public double SecondsLeft => Math.Max(0, Effect.Seconds - Stopwatch.GetElapsedTime(Began).TotalSeconds);
}
