using System;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Tests;

public static class CoreTests
{
    private const float Step = 1f / 64f;

    private static readonly MovementSettings m_Movement = new();

    private static GameMap Room(string extraBoxes = "") => GameMap.Parse("room", $$"""
        { "boxes": [ { "center": [0, -0.5, 0], "size": [100, 1, 100], "material": "floor" } {{extraBoxes}} ],
          "spawns": [ { "position": [0, 0, 0], "yaw": 0 } ] }
        """);

    private static PlayerState Walk(GameMap map, PlayerState state, InputButtons buttons, int ticks, MovementSettings? settings = null, float yaw = 0)
    {
        for (int i = 0; i < ticks; i++)
        {
            PlayerMovement.Step(ref state, new PlayerInput((uint)i, buttons, yaw, 0, 0), map, settings ?? m_Movement, Step);
        }

        return state;
    }

    [Test]
    public static void RunningReachesExactlyRunSpeed()
    {
        PlayerState state = Walk(Room(), default, InputButtons.Forward, 64);
        Check.Near(state.Velocity.Z, -m_Movement.RunSpeed, 0.01f, "speed forward");
        PlayerState diagonal = Walk(Room(), default, InputButtons.Forward | InputButtons.Right, 64);
        Check.Near(new Vector2(diagonal.Velocity.X, diagonal.Velocity.Z).Length(), m_Movement.RunSpeed, 0.01f, "diagonal speed");
        Check.That(diagonal.Velocity.X > 0, "right must be +X when looking along -Z");
    }

    [Test]
    public static void WallsStopEvenExtremeSpeeds()
    {
        GameMap map = Room(""", { "center": [0, 2, -5], "size": [10, 4, 0.1], "material": "wall" }""");
        var fast = new MovementSettings { RunSpeed = 2000, GroundAcceleration = 1e6f };
        PlayerState state = Walk(map, default, InputButtons.Forward, 64, fast);
        Check.That(state.Position.Z > -4.95f + PlayerState.HalfWidth - 0.01f, $"went through the wall to {state.Position.Z}");
    }

    [Test]
    public static void JumpGoesUpAndLands()
    {
        PlayerState state = Walk(Room(), default, InputButtons.None, 5);
        Check.That(state.OnGround, "should stand");
        float highest = 0;
        for (int i = 0; i < 80; i++)
        {
            state = Walk(Room(), state, i == 0 ? InputButtons.Jump : InputButtons.None, 1);
            highest = MathF.Max(highest, state.Position.Y);
        }

        Check.That(highest is > 0.9f and < 1.2f, $"jump height {highest}");
        Check.That(state.OnGround, "should have landed");
        Check.Near(state.Position.Y, 0, 0.01f, "height after landing");
    }

    [Test]
    public static void LowPassageNeedsCrouching()
    {
        GameMap map = Room(""", { "center": [0, 2.2, -3], "size": [10, 1.4, 2], "material": "cover" }""");
        Check.That(Walk(map, default, InputButtons.Forward, 200).Position.Z > -2, "standing player must be blocked");
        PlayerState below = Walk(map, default, InputButtons.Forward | InputButtons.Crouch, 88);
        Check.That(below.Position.Z is < -2 and > -4, $"should be below the obstacle, is at {below.Position.Z}");
        Check.That(Walk(map, below, InputButtons.None, 10).Crouching, "must not stand up inside the obstacle");
        Check.That(!Walk(map, below, InputButtons.Forward, 200).Crouching, "should stand up behind it");
    }

    [Test]
    public static void HeadBodyAndWallAreTold()
    {
        GameMap map = Room(""", { "center": [0, 2, -20], "size": [10, 4, 1], "material": "wall" }""");
        PlayerPose[] target = [new PlayerPose(7, new Vector3(0, 0, -10), false)];
        ShotResult Shoot(float height, float x = 0) => HitTest.Trace(map, new Vector3(x, height, 0), -Vector3.UnitZ, 100, target);
        Check.That(Shoot(1.65f) is { Zone: HitZone.Head, PlayerId: 7 }, "head");
        Check.That(Shoot(1.0f) is { Zone: HitZone.Body, PlayerId: 7 }, "body");
        Check.That(Shoot(1.65f, 0.25f).Zone == HitZone.None, "beside the head");
        Check.Near(Shoot(1.0f, 2).End.Z, -19.5f, 0.01f, "wall");

        PlayerPose[] behind = [new PlayerPose(7, new Vector3(0, 0, -25), false)];
        Check.That(HitTest.Trace(map, new Vector3(0, 1, 0), -Vector3.UnitZ, 100, behind).Zone == HitZone.None, "walls must protect");
    }

    [Test]
    public static void TestHallSpawnsAreFreeAndEnoughFor32()
    {
        GameMap map = GameMap.LoadBuiltIn("testhall");
        Check.That(map.Spawns.Count >= 32, "at least 32 spawns");
        foreach (SpawnPoint spawn in map.Spawns)
        {
            Aabb bounds = PlayerState.BoundsAt(spawn.Position, PlayerState.StandingHeight);
            Check.That(map.IsFree(bounds), $"spawn {spawn.Position} is inside a box");
            Check.That(map.Spawns.Count(other => bounds.Overlaps(PlayerState.BoundsAt(other.Position, 1.8f))) == 1, $"spawn {spawn.Position} overlaps another");
            Vector3 look = PlayerState.DirectionFromAngles(spawn.Yaw, 0);
            Check.That(Vector3.Dot(look, -spawn.Position) > 0, $"spawn {spawn.Position} looks at the wall");
        }
    }

    [Test]
    public static void NamesAreCleaned()
    {
        Check.That(TextRules.Clean("  Do\nmi\u202E ", 24) == "Domi", "control and direction characters");
        Check.That(TextRules.Clean(new string('x', 100), 24).Length == 24, "length");
        Check.That(TextRules.Clean("\n\t ", 24) == "", "only invisible characters");
    }
}
