using System;
using System.Linq;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>The sounds of <see cref="StepCounter"/> on every ground.</summary>
public static class Footsteps
{
    /// <summary>Everybody else is heard up to this distance.</summary>
    public const float Distance = 34;

    /// <summary>Up to here steps have their full level.</summary>
    public const float NearDistance = 5;

    private static readonly string[][] m_Steps = [.. Enum.GetValues<StepKind>().Select(kind => FilesFor("step", kind, 6))];
    private static readonly string[][] m_Landings = [.. Enum.GetValues<StepKind>().Select(kind => FilesFor("land", kind, 3))];

    public static string[] FilesOf(StepKind kind) => m_Steps[(int)kind];

    public static string[] LandingsOf(StepKind kind) => m_Landings[(int)kind];

    private static string[] FilesFor(string what, StepKind kind, int takes) =>
        [.. Enumerable.Range(1, takes).Select(take => $"base:assets/sounds/{what}_{kind.ToString().ToLowerInvariant()}_{take}.ogg")];
}
