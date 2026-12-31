using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Loose things that show damage, fall over, roll and fly away.</summary>
internal static class DecorMoveTests
{
    private static readonly TumbleObstacle[] m_Floor = [TumbleObstacle.Of(new Aabb(new Vector3(-50, -1, -50), new Vector3(50, 0, 50)))];

    [Test]
    public static void EverythingComesToRestOnTheGround()
    {
        double longest = 0;
        List<string> slow = [];
        foreach (DecorInfo type in TestMatch.BaseContent.Decor.Where(type => type.CanMove))
        {
            // Its own numbers, so that a new thing does not change how all others are thrown.
            var random = new Random(type.Id.Sum(letter => letter));
            for (int i = 0; i < 6; i++)
            {
                TumbleShape shape = type.TumbleShape;
                Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, random.NextSingle() * 6);
                Vector3 velocity = new((random.NextSingle() - 0.5f) * 12, random.NextSingle() * 4, (random.NextSingle() - 0.5f) * 12), spin = new Vector3(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f, random.NextSingle() - 0.5f) * 14;
                long started = Stopwatch.GetTimestamp();
                TumblePath path = Tumble.Run(shape, new Vector3(0, shape.Size.Y / 2, 0), turn, velocity, spin, m_Floor);
                longest = Math.Max(longest, i > 0 ? Stopwatch.GetElapsedTime(started).TotalMilliseconds : 0);
                float low = path.End.Center.Y - shape.ReachOf(path.End.Turn, Vector3.UnitY);
                Check.That(MathF.Abs(low) < 0.03f, $"{type.Id} ends {low:0.000} m above the ground after {path.Seconds:0.0} s");
                // The fastest throw is 8.5 m/s, and after 2.2 s nothing rolls freely any more.
                Check.That(!path.IsLost && path.Farthest < 17, $"{type.Id} goes {path.Farthest:0.0} m far");
                // Something that lies flat: its middle is not higher than on the side it could stand on.
                Check.That(path.End.Center.Y < (MathF.Max(shape.Size.X, MathF.Max(shape.Size.Y, shape.Size.Z)) / 2) + 0.03f, $"{type.Id} stands on a corner: {path.End} after {path.Seconds} s, {path.VelocityAt(path.Seconds - 0.05f)} {path.SpinAt(path.Seconds - 0.05f)}");
                if (path.Seconds > 5.5f)
                {
                    slow.Add(type.Id);
                }
            }
        }

        Console.WriteLine($"        at most {longest:0.00} ms for one thing, {slow.Count} are still moving after 5.5 s: {string.Join(", ", slow.Distinct())}");
        Check.That(slow.Count < 25, "most things lie still soon");
    }

    [Test]
    public static void NothingFallsThroughWallsOrFloors()
    {
        foreach (string id in new[] { "base:karawanserei", "base:borgo", "base:freibad", "base:power_plant", "base:pegelturm", "base:uboot" })
        {
            ThrowAll(TestMatch.BaseContent.Maps[id]);
        }
    }

    private static void ThrowAll(GameMap map)
    {
        var field = new DecorField(map, TestMatch.BaseContent.Decor);
        var random = new Random(7);
        int inside = 0, lost = 0, count = 0, deep = 0;
        double time = 0;
        for (int i = 0; i < field.Count; i++)
        {
            if (!field[i].Type.CanMove)
            {
                continue;
            }

            float turn = random.NextSingle() * MathF.Tau;
            long started = Stopwatch.GetTimestamp();
            if (field.Push(i, map, new Vector3(MathF.Cos(turn) * 7, 3, MathF.Sin(turn) * 7), new Vector3(3, 1, 2), 0, float.NegativeInfinity) is not (DecorPush push, TumblePath path))
            {
                continue;
            }

            count++;
            time += Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            lost += path.IsLost ? 1 : 0;
            Vector3 end = push.End;
            (float sunk, Aabb ground) = SunkIn(map, field[i].Type.TumbleShape, end, push.EndTurn);
            if (sunk > 0.04f && !path.IsAfloat)
            {
                deep++;
                Console.WriteLine($"        {field[i].Type.Id} from {field[i].Home} is {sunk:0.00} m deep at {end} in {ground.Min} {ground.Max} after {path.Seconds:0.0} s, pushed by {push.Velocity}");
            }

            if (map.Boxes.FirstOrDefault(box => box.Bounds.Overlaps(new Aabb(end - new Vector3(0.01f), end + new Vector3(0.01f)))) is MapBox wall)
            {
                inside++;
                Console.WriteLine($"        {field[i].Type.Id} from {field[i].Home} to {end} in {wall.Bounds}, pushed by {push.Velocity}");
            }
        }

        Console.WriteLine($"        {map.Id}: {count} things thrown, {lost} lost, {inside} with their middle in a wall, {deep} with a corner in one, {time / count:0.00} ms for each");
        Check.That(count > 100 && lost == 0 && inside == 0 && deep < 4, $"{map.Id}: {lost} lost, {inside} inside of a wall and {deep} with a corner in one");
    }

    /// <summary>How far the lowest corner is in the map, and where. Only what looks out at the top counts, as something that lies in the ground does.</summary>
    private static (float Depth, Aabb Where) SunkIn(GameMap map, TumbleShape shape, Vector3 center, Quaternion turn)
    {
        (float Depth, Aabb Where) worst = default;
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                for (int z = -1; z <= 1; z++)
                {
                    // Something round has no corners on its two rims.
                    Vector3 local = new Vector3(x, y, z);
                    float across = shape.Round < 0 ? 1 : new Vector2(local[(shape.Round + 1) % 3], local[(shape.Round + 2) % 3]).Length();
                    float along = shape.Round < 0 ? 0 : local[shape.Round];
                    local /= MathF.Max(1, across);
                    if (shape.Round >= 0)
                    {
                        local[shape.Round] = along;
                    }

                    Vector3 place = center + Vector3.Transform(local * shape.Size / 2, turn);
                    foreach (MapBox box in map.Boxes)
                    {
                        Vector3 low = place - box.Bounds.Min, high = box.Bounds.Max - place;
                        float depth = MathF.Min(MathF.Min(MathF.Min(low.X, low.Y), low.Z), MathF.Min(MathF.Min(high.X, high.Y), high.Z));
                        if (depth > worst.Depth)
                        {
                            worst = (depth, box.Bounds);
                        }
                    }
                }
            }
        }

        return worst;
    }

    [Test]
    public static void OnAStaircaseNothingLiesInTheSteps()
    {
        // Every step reaches down to the ground, as in the maps.
        TumbleObstacle[] stairs = [.. m_Floor, .. Enumerable.Range(0, 12).Select(i => TumbleObstacle.Of(new Aabb(new Vector3(i * 0.3f, -0.1f, -1), new Vector3(6, 0.2f + (i * 0.2f), 1))))];
        var random = new Random(3);
        float deepest = 0;
        foreach (string id in new[] { "base:candelabrum", "base:lounger", "base:chair", "base:crate_small", "base:locker", "base:hand_truck" })
        {
            TumbleShape shape = Type(id).TumbleShape;
            for (int i = 0; i < 20; i++)
            {
                Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, random.NextSingle() * 6);
                TumblePath path = Tumble.Run(shape, new Vector3(2.5f, 3.5f, 0), turn, new Vector3(random.NextSingle() - 0.5f, 0, random.NextSingle() - 0.5f), new Vector3(random.NextSingle() - 0.5f, 0, random.NextSingle() - 0.5f) * 6, stairs);
                Quaternion back = Quaternion.Conjugate(path.End.Turn);
                for (int stair = 0; stair < 12; stair++)
                {
                    for (float z = -1; z <= 1; z += 0.02f)
                    {
                        // The edge of a step, seen from the thing
                        Vector3 inside = (shape.Size / 2) - Vector3.Abs(Vector3.Transform(new Vector3(stair * 0.3f, 0.2f + (stair * 0.2f), z) - path.End.Center, back));
                        float depth = MathF.Min(inside.X, MathF.Min(inside.Y, inside.Z));
                        deepest = MathF.Max(deepest, depth);
                    }
                }
            }
        }

        Console.WriteLine($"        the deepest edge of a step is {deepest:0.000} m in a thing");
        Check.That(deepest < 0.04f, $"an edge of a step is {deepest:0.00} m in a thing");
    }

    [Test]
    public static void ABarrelRollsAndACrateSlides()
    {
        DecorInfo barrel = Type("base:barrel"), crate = Type("base:crate");
        TumblePath rolls = Tumble.Run(barrel.TumbleShape, new Vector3(0, 0.3f, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2), new Vector3(2.5f, 0, 0), default, m_Floor);
        TumblePath slides = Tumble.Run(crate.TumbleShape, new Vector3(0, 0.45f, 0), Quaternion.Identity, new Vector3(2.5f, 0, 0), default, m_Floor);
        Check.That(rolls.Farthest > 2 && rolls.Farthest < 9 && slides.Farthest is > 0.2f and < 1, $"{rolls.Farthest:0.0} m and {slides.Farthest:0.0} m");
        TumblePath rests = Tumble.Run(crate.TumbleShape, new Vector3(0, 0.45f, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.4f), default, default, m_Floor);
        Check.That(rests.Farthest < 0.004f && rests.Seconds < 0.5f, $"what stands stays: {rests.Farthest} m in {rests.Seconds} s");
    }

    [Test]
    public static void ShotsLeaveTracesAndTurnThingsOver()
    {
        using TestMatch match = Start([Thing("base:chair_gothic", 0, 0, -3), Thing("base:locker", 3, 0, -3)]);
        TestPlayer shooter = Shooter(match, "base:pistol_revolver", pitch: 0);
        Fire(match, shooter);
        DecorPiece known = match.Server.DecorPieces[0];
        match.RunUntil(() => shooter.Client.Decor[0].Hits.Count == 1, 2, "the client knows the trace");
        DecorHit hit = shooter.Client.Decor[0].Hits[0];
        Check.That(hit.Kind == DecorHitKind.Bullet && hit.At.Y is > 1.4f and < 1.8f && MathF.Abs(MathF.Abs(hit.At.Z) - 0.265f) < 0.02f, $"where it was hit: {hit}");
        Check.That(shooter.Client.Decor[0].Damage > 0.5f && shooter.Client.Decor[1].Damage == 0, "it looks damaged, the other one does not");
        match.RunUntil(() => { shooter.Client.FloatDecor(); return shooter.Client.Decor[0].WasPushed && !shooter.Client.Decor[0].IsMoving && !known.IsMoving; }, 8, "it falls");
        Vector3 up = Vector3.Transform(Vector3.UnitY, known.Rotation);
        Check.That(MathF.Abs(up.Y) < 0.5f, $"the chair lies on the ground: {up}");
        SamePlace(shooter.Client.Decor[0], known);
        Check.That(known.Position.Z < -3, "away from the one who shot");
    }

    [Test]
    public static void EverybodySeesTheSameWay()
    {
        using TestMatch match = Start(Enumerable.Range(0, 30).Select(i => Thing(new[] { "base:barrel", "base:chair", "base:cone", "base:crate_small", "base:carton" }[i % 5], -7 + (i % 15), 0, -4 - (i / 15 * 2), i * 23)));
        TestPlayer first = match.Join("A");
        match.Run(0.3);
        // Damage that hurts hardly anything, so that all of them fly.
        ((IScriptWorld)match.Server).Explode(new Vector3(0, 0.3f, -2.5f), 9, 25, null);
        match.Run(0.5);
        first.Client.FloatDecor();
        Check.That(match.Server.DecorPieces.Moving.Count > 3, $"{match.Server.DecorPieces.Moving.Count} things are in the air");
        TestPlayer late = match.Join("B");
        match.RunUntil(() =>
        {
            first.Client.FloatDecor();
            late.Client.FloatDecor();
            return match.Server.DecorPieces.Moving.Count == 0 && first.Client.Decor.Moving.Count == 0 && late.Client.Decor.Moving.Count == 0;
        }, 12, "everything lies still");
        int moved = 0;
        for (int i = 0; i < 30; i++)
        {
            DecorPiece known = match.Server.DecorPieces[i];
            moved += known.WasPushed ? 1 : 0;
            Check.That(first.Client.Decor[i].Gone == known.Gone && late.Client.Decor[i].Gone == known.Gone && late.Client.Decor[i].Hits.Count == known.Hits.Count && late.Client.Decor[i].Damage == known.Damage, "both know the damage");
            if (!known.Gone)
            {
                SamePlace(first.Client.Decor[i], known);
                SamePlace(late.Client.Decor[i], known);
            }
        }

        Check.That(moved > 8, $"{moved} things have moved");
        Console.WriteLine($"        {moved} things moved, one push took the server at most {match.Server.LongestPush:0.00} ms");
        ((IScriptWorld)match.Server).ClearField();
        match.Run(0.5);
        foreach (DecorField field in new[] { match.Server.DecorPieces, first.Client.Decor, late.Client.Decor })
        {
            Check.That(Enumerable.Range(0, 30).All(i => !field[i].WasPushed && !field[i].Gone && field[i].Damage == 0 && field[i].Hits.Count == 0 && Vector3.Distance(field[i].Position, field[i].Home) < 0.001f), "a new round begins with everything whole and at its place");
        }
    }

    [Test]
    public static void TheNextRoundBeginsWithEverythingAtItsPlace()
    {
        string[] types = ["base:barrel", "base:chair", "base:mug", "base:crate_small", "base:locker"];
        using TestMatch match = Start(
            Enumerable.Range(0, 20).Select(i => Thing(types[i % 5], -10 + i, 0, 8, i * 31)),
            new GameSettings { ModeId = "base:tactical", Rules = new Dictionary<string, double> { ["prepare_time"] = 1, ["end_time"] = 1 } });
        TestPlayer[] players = [match.Join("A", waits: true), match.Join("B", waits: true)];
        var world = (IScriptWorld)match.Server;
        DecorField[] fields = [match.Server.DecorPieces, players[0].Client.Decor, players[1].Client.Decor];
        match.RunUntil(() => world.Phase == "live", 20, "a round");
        for (int i = -8; i <= 8; i += 4)
        {
            world.Explode(new Vector3(i, 0.3f, 7), 5, 60, null);
        }

        match.Run(0.4);
        players[0].Client.FloatDecor();
        players[1].Client.FloatDecor();
        Check.That(fields.All(field => Enumerable.Range(0, 20).Count(i => field[i].WasPushed || field[i].Gone) > 10), "the round has left its traces everywhere");
        // Some of it is still in the air when the round ends.
        world.Players[0].Hurt(1000, null);
        match.RunUntil(() => world.Decor.All(piece => !piece.Broken) && Enumerable.Range(0, 20).All(i => !match.Server.DecorPieces[i].WasPushed), 20, "the next round");
        match.Run(1.5);
        players[0].Client.FloatDecor();
        players[1].Client.FloatDecor();
        foreach (DecorField field in fields)
        {
            for (int i = 0; i < 20; i++)
            {
                DecorPiece piece = field[i];
                Check.That(!piece.Gone && !piece.WasPushed && piece.Hits.Count == 0 && piece.Damage == 0 && Vector3.Distance(piece.Position, piece.Home) < 0.001f, $"{piece.Type.Id} is whole and at its place");
            }
        }
    }

    [Test]
    public static void WhatStoodOnSomethingFallsDown()
    {
        using TestMatch match = Start([Thing("base:table_wood", 0, 0, -4), Thing("base:mug", 0, 0.8f, -4), Thing("base:tins", 0.3f, 0.8f, -4)]);
        TestPlayer player = match.Join("A");
        Shooter(match, "base:shotgun_pump", pitch: -0.24f);
        for (int i = 0; i < 4 && !Gone(match, 0); i++)
        {
            Fire(match, player);
            match.Run(0.9);
        }

        Check.That(Gone(match, 0), "the table breaks");
        match.Run(2);
        DecorPiece tins = match.Server.DecorPieces[2];
        Check.That(Gone(match, 1) && !Gone(match, 2), "a mug breaks on the ground, tins do not");
        Check.That(tins.Center.Y < 0.3f, $"nothing is left in the air: {tins.Center}");
    }

    [Test]
    public static void MetalStaysAsAWreck()
    {
        const string Script = """game.on("DecorBroken", function(event) print("broken " .. event.type) end)""";
        using TestMatch match = Start([Thing("base:barrel", 0, 0, -4)], script: Script);
        Shooter(match, "base:knife", pitch: 0);
        var world = (IScriptWorld)match.Server;
        world.Explode(new Vector3(0, 0.2f, -3), 8, 300, null);
        match.Run(4);
        world.Explode(match.Server.DecorPieces[0].Center + new Vector3(0, 0.2f, 1), 8, 300, null);
        match.Run(0.3);
        Check.That(!Gone(match, 0) && match.Server.DecorPieces[0].Damage == 1, "bent, but still there");
        Check.That(match.Log.Count(line => line.Contains("broken base:barrel", StringComparison.Ordinal)) == 1, "scripts hear about it once");
    }

    [Test]
    public static void InPropHuntEverythingStaysStill()
    {
        using TestMatch match = Start([Thing("base:chair", 0, 0, -3), Thing("base:barrel", 2, 0, -3), Thing("base:locker", 4, 0, -3)], new GameSettings { ModeId = "base:prop_hunt" });
        TestPlayer player = match.Join("A");
        TestPlayer other = match.Join("B");
        match.Run(1);
        ((IScriptWorld)match.Server).Explode(new Vector3(1, 0.3f, -2), 6, 30, null);
        match.Run(1);
        player.Client.FloatDecor();
        Check.That(Enumerable.Range(0, 3).All(i => !match.Server.DecorPieces[i].WasPushed && match.Server.DecorPieces[i].Damage == 0 && !player.Client.Decor[i].WasPushed && player.Client.Decor[i].Hits.Count == 0), "no push and no trace");
    }

    [Test]
    public static void ManyThingsAtOnceDoNotHoldUpTheServer()
    {
        foreach (string id in new[] { "base:freight_yard", "base:borgo", "base:fischerdorf", "base:pegelturm", "base:skigebiet", "base:flugzeughalle", "base:uboot" })
        {
            using var match = new TestMatch(TestMatch.Defaults with { MapId = id });
            match.Join("A");
            match.Run(0.5);
            DecorField field = match.Server.DecorPieces;
            // Where most things stand
            Vector3 place = Enumerable.Range(0, field.Count).Where(i => field[i].Type.CanMove).Select(i => field[i].Center).MaxBy(center => Enumerable.Range(0, field.Count).Count(i => field[i].Type.CanMove && Vector3.Distance(field[i].Center, center) < 6));
            for (int round = 0; round < 2; round++)
            {
                match.Server.Explode(place + new Vector3(0.3f, 0.5f, 0.3f), 8.5f, 98, null);
                double worst = 0;
                int most = 0;
                for (int i = 0; i < 90; i++)
                {
                    long started = Stopwatch.GetTimestamp();
                    match.Run(1.0 / 60);
                    worst = Math.Max(worst, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
                    most = Math.Max(most, field.Moving.Count);
                }

                Console.WriteLine($"        {id}: {most} things in the air, a single push took at most {match.Server.LongestPush:0.0} ms");
                match.Server.ClearField();
            }
        }
    }

    private static DecorInfo Type(string id) => TestMatch.BaseContent.Decor.First(type => type.Id == id);

    private static void SamePlace(DecorPiece one, DecorPiece other)
    {
        float turned = MathF.Abs(Quaternion.Dot(one.Rotation, other.Rotation));
        Check.That(Vector3.Distance(one.Center, other.Center) < 0.01f && turned > 0.999f, $"{one.Type.Id} at {one.Center} and {other.Center}, {turned}");
    }

    private static string Thing(string type, float x, float y, float z, float yaw = 0) => DecorTests.Thing(type, x, y, z, yaw);

    private static TestMatch Start(IEnumerable<string> things, GameSettings? settings = null, string script = "") => DecorTests.Start(things, settings, script);

    private static TestPlayer Shooter(TestMatch match, string weapon, float pitch) => DecorTests.Shooter(match, weapon, pitch);

    private static void Fire(TestMatch match, TestPlayer player) => DecorTests.Fire(match, player);

    private static bool Gone(TestMatch match, int index) => DecorTests.Gone(match, index);
}
