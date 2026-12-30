using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Loose things on water: how high, how far, and that everybody sees the same.</summary>
internal static class FloatTests
{
    private const float Step = 0.25f;

    private static readonly IReadOnlyList<DecorInfo> m_Types = TestMatch.BaseContent.Decor;

    private static DecorField FieldOf(string map) => new(TestMatch.BaseContent.Maps[map], m_Types);

    /// <summary>A room of 10 m with a ceiling, half filled.</summary>
    private static DecorField Room(string things, float ceiling = 4) => new(GameMap.Parse("test:room", $$"""
        { "boxes": [ { "center": [0, -0.5, 0], "size": [10, 1, 10], "material": "a" }, { "center": [0, {{(ceiling + 0.5f).ToString(System.Globalization.CultureInfo.InvariantCulture)}}, 0], "size": [10, 1, 10], "material": "a" } ],
          "spawns": [ { "position": [0, 0, 0], "yaw": 0 } ], "water": { "start": -1, "steps": [9] }, "decor": [ {{things}} ] }
        """), m_Types);

    [Test]
    public static void LightThingsRiseAndHeavyOnesStay()
    {
        DecorField field = Room("""{ "type": "base:crate", "position": [0, 0, 0] }, { "type": "base:barrel", "position": [3, 0, 3] }""");
        field.Float(0.1f, 50);
        Check.That(field[0].Position == Vector3.Zero && !field[0].Afloat, "a hand of water does not lift a crate");
        field.Float(2, 50);
        Check.That(field[0].Afloat && MathF.Abs(field[0].Center.Y - (2 - 0.36f + 0.45f)) < 0.05f, $"the crate swims at {field[0].Center}");
        Check.That(field[1].Position == new Vector3(3, 0, 3) && !field[1].Afloat, "metal sinks");
        field.Float(9, 50);
        Check.That(field[0].Center.Y < 4 - 0.44f, $"the ceiling holds it back: {field[0].Center}");
        field.Float(-1, 50);
        Check.That(field[0].Position == Vector3.Zero && field[0].Rotation == Quaternion.Identity, "back on the ground at its place");
    }

    [Test]
    public static void WhatStandsOnATableComesAlong()
    {
        DecorField field = Room("""{ "type": "base:table_wood", "position": [0, 0, 0], "yaw": 30 }, { "type": "base:mug", "position": [0.3, 0.8, 0.1] }, { "type": "base:chair", "position": [3, 0, 3] }""");
        field.Float(2, 77);
        Vector3 seen = Vector3.Transform(field[1].Position - field[0].Position, Quaternion.Conjugate(field[0].Rotation));
        Vector3 before = Vector3.Transform(new Vector3(0.3f, 0.8f, 0.1f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.PI / 6));
        Check.That(field[1].Afloat && Vector3.Distance(seen, before) < 0.001f, $"the mug stands where it stood on the table: {seen}, {before}");
        Check.That(field[1].Position.Y > 2, "and it is dry");
        Check.That(MathF.Abs(Vector3.Transform(Vector3.UnitY, field[2].Rotation).Y) < 0.2f, "a chair falls over");
        Check.That(field.Take(0).Count == 2, "with the table the mug is gone, too");
    }

    [Test]
    public static void OnlyWhatStillStandsThereBreaksToo()
    {
        DecorField field = Room("""{ "type": "base:locker", "position": [0, 0, 0] }, { "type": "base:carton", "position": [0, 1.8, 0] }""");
        field.Float(3, 5);
        Check.That(field[1].Afloat && !field[0].Afloat, "the box swims away from the locker");
        Check.That(field.Take(0).Count == 1 && !field[1].Gone, "so it does not break with it");
    }

    [Test]
    public static void ThePlaceDoesNotDependOnThePast()
    {
        DecorField one = FieldOf("base:pegelturm"), two = FieldOf("base:pegelturm");
        for (int i = 0; i < 200; i++)
        {
            one.Float(i * 0.05f, i);
        }

        two.Float(9.95f, 199);
        Check.That(Enumerable.Range(0, one.Count).All(i => one[i].Position == two[i].Position && one[i].Rotation == two[i].Rotation), "who comes later sees the same");
    }

    [Test]
    public static void NothingJumpsOrEntersAWall()
    {
        foreach (string id in new[] { "base:pegelturm", "base:freibad", "base:fischerdorf" })
        {
            GameMap map = TestMatch.BaseContent.Maps[id];
            DecorField field = FieldOf(id);
            var watch = Stopwatch.StartNew();
            field.Float(-1, 0);
            double planned = watch.Elapsed.TotalMilliseconds;
            int[] floating = [.. field.Floating];
            Vector3[] last = [.. floating.Select(index => field[index].Center)];
            HashSet<string> wrong = [];
            HashSet<int> moved = [];
            float fastest = 0, farthest = 0;
            double steps = 0;
            int count = 0;
            for (double seconds = 0; seconds < 560; seconds += Step, count++)
            {
                float level = map.Water?.At(seconds, toTheEnd: false).Level ?? float.NegativeInfinity;
                watch.Restart();
                field.Float(level, seconds);
                steps += watch.Elapsed.TotalMilliseconds;
                for (int i = 0; i < floating.Length; i++)
                {
                    DecorPiece piece = field[floating[i]];
                    float speed = Vector3.Distance(piece.Center, last[i]) / Step;
                    fastest = MathF.Max(fastest, count == 0 ? 0 : speed);
                    if (count > 0 && speed > 1.6f)
                    {
                        wrong.Add($"{piece.Type.Id} from {piece.Rest} moves with {speed:0.0} m/s at {seconds:0} s");
                    }

                    last[i] = piece.Center;
                    if (!piece.Afloat)
                    {
                        continue;
                    }

                    moved.Add(floating[i]);
                    farthest = MathF.Max(farthest, new Vector2(piece.Center.X - piece.Rest.X, piece.Center.Z - piece.Rest.Z).Length());
                    // What hangs in a shelf of the map is in a wall already.
                    if (count % 4 == 0 && map.Boxes.Any(box => Inside(box.Bounds, piece.Center) && !Inside(box.Bounds, piece.Rest + new Vector3(0, piece.Type.Extent.Y / 2, 0))))
                    {
                        wrong.Add($"{piece.Type.Id} from {piece.Rest} is in a wall at {piece.Center}, {seconds:0} s");
                    }
                }
            }

            Console.WriteLine($"  {id}: {floating.Length} can float, {moved.Count} did, up to {farthest:0.0} m away and {fastest:0.00} m/s, planned in {planned:0} ms, {steps / count:0.000} ms per step");
            Check.That(moved.Count > 0 && farthest > 0.3f, $"{id}: something moves");
            Check.That(wrong.Count == 0, $"{id}: {wrong.Count}\n{string.Join("\n", wrong.Take(12))}");
        }

        static bool Inside(Aabb box, Vector3 point) => Vector3.Max(box.Min, point) == point && Vector3.Min(box.Max, point) == point;
    }

    [Test]
    public static void FloatingThingsSeldomTouchEachOther()
    {
        DecorField field = FieldOf("base:pegelturm");
        HashSet<(int, int)> touching = [];
        int moments = 0, sum = 0, most = 0;
        foreach (float level in new[] { 1.8f, 6.8f, 11.8f, 16.8f, 21.8f })
        {
            for (int seconds = 0; seconds < 300; seconds += 15, moments++)
            {
                field.Float(level, seconds);
                int[] rafts = [.. field.Floating.Where(index => field[index].Afloat && field[index].Raft is null && field[index].Center.Y > level - 1)];
                int now = 0;
                foreach (int one in rafts)
                {
                    foreach (int other in rafts.Where(other => other != one && Vector3.Distance(field[one].Center, field[other].Center) < field[one].Radius + field[other].Radius))
                    {
                        if (Corners(field[one]).Any(corner => field[other].Intersect(corner, Vector3.UnitX) == 0))
                        {
                            now++;
                            touching.Add((Math.Min(one, other), Math.Max(one, other)));
                        }
                    }
                }

                (sum, most) = (sum + now, Math.Max(most, now));
            }
        }

        Console.WriteLine($"  {(float)sum / moments:0.0} pairs overlap at one moment on average, at most {most}: {string.Join(", ", touching.Select(pair => $"{field[pair.Item1].Type.Id[5..]}+{field[pair.Item2].Type.Id[5..]}"))}");
        Check.That((float)sum / moments < 1.5f, "only a few of them overlap");

        // A little inside of the box, because touching is no harm.
        static IEnumerable<Vector3> Corners(DecorPiece piece) =>
            from x in new[] { -0.4f, 0, 0.4f }
            from y in new[] { 0.1f, 0.5f, 0.9f }
            from z in new[] { -0.4f, 0, 0.4f }
            select piece.Position + Vector3.Transform(new Vector3(x, y, z) * piece.Type.Extent, piece.Rotation);
    }

    [Test]
    public static void RingsAndBuoysStayInTheirWater()
    {
        foreach ((string id, string type, int least) in new[] { ("base:freibad", "base:swim_ring", 7), ("base:fischerdorf", "base:buoy", 6) })
        {
            GameMap map = TestMatch.BaseContent.Maps[id];
            DecorField field = FieldOf(id);
            for (double seconds = 0; seconds < 300; seconds += 3)
            {
                field.Float(float.NegativeInfinity, seconds);
                DecorPiece[] wet = [.. Enumerable.Range(0, field.Count).Select(index => field[index]).Where(piece => piece.Afloat)];
                Check.That(wet.Count(piece => piece.Type.Id == type) >= least, $"{id}: enough of them float");
                Check.That(wet.All(piece => map.Pools.Any(pool => piece.Center.X - (piece.Type.Extent.X / 2) > pool.Area.Min.X && piece.Center.X + (piece.Type.Extent.X / 2) < pool.Area.Max.X
                    && piece.Center.Z - (piece.Type.Extent.Z / 2) > pool.Area.Min.Z && piece.Center.Z + (piece.Type.Extent.Z / 2) < pool.Area.Max.Z
                    && MathF.Abs(piece.Center.Y - pool.Level) < 0.3f)), $"{id}: all of them are in a basin, at its surface");
            }
        }
    }

    [Test]
    public static void PropHuntKeepsEverythingStill()
    {
        DecorField tower = FieldOf("base:pegelturm"), pool = FieldOf("base:freibad");
        tower.Float(9, 100, still: true);
        Check.That(Enumerable.Range(0, tower.Count).All(index => tower[index].Position == tower[index].Rest), "nothing moves in the tower");
        pool.Float(float.NegativeInfinity, 100, still: true);
        Vector3[] before = [.. Enumerable.Range(0, pool.Count).Select(index => pool[index].Position)];
        pool.Float(float.NegativeInfinity, 130, still: true);
        Check.That(Enumerable.Range(0, pool.Count).All(index => pool[index].Position == before[index]), "nothing moves in the pool");
        Check.That(TestMatch.BaseContent.Modes["base:prop_hunt"].StillDecor && TestMatch.BaseContent.Modes.Values.Count(mode => mode.StillDecor) == 1, "only this mode does so");
    }

    [Test]
    public static void ServerAndPlayersSeeThemAtTheSamePlace()
    {
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = "base:deathmatch", MapId = "base:pegelturm" });
        TestPlayer first = match.Join("A");
        match.Run(0.5);
        match.Server.SetWaterClock(85);
        match.Run(0.5);
        TestPlayer late = match.Join("B");
        match.Run(1);
        var world = (IScriptWorld)match.Server;
        int afloat = 0;
        foreach (TestPlayer player in new[] { first, late })
        {
            player.Client.FloatDecor();
            foreach (ScriptDecor piece in world.Decor)
            {
                DecorPiece seen = player.Client.Decor[piece.Id];
                afloat += seen.Afloat ? 1 : 0;
                Check.That(Vector3.Distance(seen.Position, piece.Position) < 0.12f, $"{piece.Type}: {seen.Position} for the player, {piece.Position} on the server");
            }
        }

        Check.That(afloat > 20, $"{afloat} things float");
        // A shot has to meet the thing where it is now, not where it stood.
        ScriptDecor target = world.Decor.First(piece => first.Client.Decor[piece.Id] is { Afloat: true, Raft: null } seen && seen.Type.Id == "base:cable_drum");
        Check.That(world.FindDecor(target.Position + new Vector3(0, 0.05f, 0) - new Vector3(0, 1, 0), Vector3.UnitY, 1.5f, 0) is not null, "a ray meets it on the water");
    }
}
