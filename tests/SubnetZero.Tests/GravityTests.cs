using System;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Little gravity, changing gravity, and maps that still keep everybody inside.</summary>
internal static class GravityTests
{
    [Test]
    public static void GravityChangesForEverybodyAtTheSameTime()
    {
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = "base:deathmatch", GravityChangeSeconds = 1.5f, KillLimit = 0 });
        TestPlayer a = match.Join("A");
        TestPlayer b = match.Join("B");
        var seen = new System.Collections.Generic.List<float>();
        void Look()
        {
            float now = a.Client.Session.Movement.Gravity;
            if (seen.Count == 0 || seen[^1] != now)
            {
                seen.Add(now);
            }
        }

        match.Run(9, Look);
        // Chance may change between the same two for a while.
        for (int more = 0; more < 10 && seen.Distinct().Count() < 3; more++)
        {
            match.Run(1.5, Look);
        }

        match.Run(0.2);
        Check.That(seen.Count >= 5 && seen.Distinct().Count() >= 3, string.Join(", ", seen));
        Check.That(a.Client.Session.Movement == b.Client.Session.Movement, "the same for both");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void NobodyLeavesAMapEvenWithoutWeight()
    {
        MovementSettings movement = new MovementSettings() with { Gravity = 1.2f };
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values)
        {
            Check.That(map.Spawns.All(spawn => Inside(map, spawn.Position)), $"{map.Id}: starting points outside of {map.EdgeMin} to {map.EdgeMax}");
            foreach (SpawnPoint spawn in map.Spawns.Where((_, i) => i % 7 == 0))
            {
                for (int turn = 0; turn < 8; turn++)
                {
                    var state = new PlayerState { Position = spawn.Position, OnGround = true };
                    for (uint tick = 0; tick < 64 * 25; tick++)
                    {
                        var input = new PlayerInput { Sequence = tick, Buttons = InputButtons.Forward | InputButtons.Jump, Yaw = turn * MathF.PI / 4 };
                        PlayerMovement.Step(ref state, input, map, movement, 1 / 64f);
                    }

                    Check.That(Inside(map, state.Position) && state.Position.Y > -8, $"{map.Id}: from {spawn.Position} to {state.Position}");
                }
            }
        }
    }

    private static bool Inside(GameMap map, Vector3 position) =>
        position.X >= map.EdgeMin.X && position.X <= map.EdgeMax.X && position.Z >= map.EdgeMin.Z && position.Z <= map.EdgeMax.Z;
}
