using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Tests;

/// <summary>Windows that crack and fall out of their frames.</summary>
internal static class PaneTests
{
    [Test]
    public static void ShardsFillTheWholeSheet()
    {
        for (int seed = 0; seed < 60; seed++)
        {
            var half = new Vector2(0.15f + (seed % 7 * 0.2f), 0.2f + (seed % 5 * 0.3f));
            var glass = new GlassFracture(half, half * new Vector2(((seed % 9) - 4) / 4.4f, ((seed % 11) - 5) / 5.2f), seed);
            foreach (float largest in new[] { float.MaxValue, 0.22f })
            {
                List<Vector2[]> shards = glass.Shards(largest);
                float whole = half.X * half.Y * 4, sum = shards.Sum(GlassFracture.AreaOf);
                Check.That(sum > whole * 0.9f && sum < whole * 1.04f, $"{seed}: {sum} of {whole} square meters");
                Check.That(shards.All(shard => shard.All(point => MathF.Abs(point.X) <= half.X + 0.001f && MathF.Abs(point.Y) <= half.Y + 0.001f)), $"{seed}: inside of the frame");
                Check.That(shards.Count is > 10 and < 1200, $"{seed}: {shards.Count} shards");
            }

            Check.That(glass.Cracks().Count > 15, $"{seed}: cracks");
            Check.That(glass.Teeth().Count is > 3 and < 80, $"{seed}: {glass.Teeth().Count} teeth in the frame");
        }

        Check.That(Of(3).SequenceEqual(Of(3)) && !Of(3).SequenceEqual(Of(4)), "the same hit gives the same cracks");

        static IEnumerable<Vector2> Of(int seed) => new GlassFracture(new Vector2(0.5f, 0.7f), Vector2.Zero, seed).Shards().SelectMany(shard => shard);
    }

    [Test]
    public static void OnlyFlatUprightGlassIsASheet()
    {
        Vector3[] window = [new(-0.5f, 1, 2), new(0.5f, 1, 2), new(0.5f, 2.5f, 2), new(-0.5f, 2.5f, 2)];
        MapPane pane = PaneFinder.Sheets(window, [0, 1, 2, 0, 2, 3], false).Single();
        Check.That(Vector3.Distance(pane.Center, new Vector3(0, 1.75f, 2)) < 0.001f && Vector3.Distance(pane.Normal, Vector3.UnitZ) < 0.001f, $"{pane.Center} {pane.Normal}");
        Check.Near(pane.HalfSize.X, 0.5f, 0.001f, "width");
        Check.Near(pane.HalfSize.Y, 0.75f, 0.001f, "height");
        Check.That(pane.Hit(new Vector3(0.25f, 1.75f, 5), -Vector3.UnitZ, 2.9f) is (3, { X: > 0.49f and < 0.51f }), "a bullet that ends at the wall in front of it");
        Check.That(pane.Hit(new Vector3(0, 1.75f, -5), Vector3.UnitZ, 20) is null, "not from inside of the wall");
        Check.That((pane with { IsClear = true }).Hit(new Vector3(0, 1.75f, -5), Vector3.UnitZ, 20) is not null, "but clear glass from both sides");
        Check.That(!PaneFinder.Sheets(window, [0, 1, 2], false).Any(), "a triangle");
        Check.That(!PaneFinder.Sheets([.. window.Select(point => new Vector3(point.X, 3, point.Y))], [0, 2, 1, 0, 3, 2], false).Any(), "a glass roof");
        Check.That(!PaneFinder.Sheets([.. window.Select(point => point * 0.05f)], [0, 1, 2, 0, 2, 3], false).Any(), "a tiny lamp");
    }

    [Test]
    public static void TheMapsHaveGlassThatCanBeReached()
    {
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values)
        {
            Console.WriteLine($"    {map.Id}: {map.Panes.Count} sheets, {map.Panes.Count(pane => pane.IsClear)} clear, health {(map.Panes.Count > 0 ? map.Panes.Min(pane => pane.Health) : 0):0} to {(map.Panes.Count > 0 ? map.Panes.Max(pane => pane.Health) : 0):0}");
            Check.That(map.Panes.Count < PaneFinder.MaxPanes, $"{map.Id}: {map.Panes.Count}");
            Check.That(ReferenceEquals(map.Panes, map.WithStages([1]).Panes), $"{map.Id}: the same glass with a hole in a wall");
        }

        Check.That(TestMatch.BaseContent.Maps["base:arena"].Panes.Count > 300, "windows of the houses around the arena");
        Check.That(TestMatch.BaseContent.Maps["base:borgo"].Panes.Count > 300, "windows of Borgo");
        Check.That(TestMatch.BaseContent.Maps["base:pegelturm"].Panes.Count > 300, "glass bricks of the tower");
        Check.That(TestMatch.BaseContent.Maps["base:power_plant"].Panes.Count > 300, "windows of the power plant");
        Check.That(TestMatch.BaseContent.Maps["base:fischerdorf"].Panes.Count > 80, "windows of the village");
        Check.That(TestMatch.BaseContent.Maps["base:wadi"].Panes.Count > 40, "windows of Wadi");
    }

    [Test]
    public static void WindowsCrackAndBreakForEverybodyUntilTheNextRound()
    {
        using var match = new TestMatch(new GameSettings { MapId = "base:wadi", SpawnProtectionSeconds = 0 });
        TestPlayer early = match.Join("A");
        GameMap map = early.Client.Map;
        int index = Enumerable.Range(0, map.Panes.Count).First(i => map.Panes[i].Area > 0.6f && map.Panes[i].Center.Y < 4 && map.IsFreeLine(map.Panes[i].Center + (map.Panes[i].Normal * 0.4f), map.Panes[i].Normal * 2));
        MapPane pane = map.Panes[index];
        match.Server.Explode(pane.Center + (pane.Normal * 2) - new Vector3(0, 0.15f, 0), 3, (int)(pane.Health * 0.9f), null);
        match.Run(0.3);
        Check.That(early.Client.Panes[index] == PaneStage.Cracked, $"cracks first: {early.Client.Panes[index]}");
        TestPlayer late = match.Join("B");
        match.Run(0.5);
        Check.That(late.Client.Panes[index] == PaneStage.Cracked, "whoever comes later sees them, too");
        match.Server.Explode(pane.Center + (pane.Normal * 2) - new Vector3(0, 0.15f, 0), 3, 150, null);
        match.Run(0.3);
        Check.That(early.Client.Panes[index] == PaneStage.Broken && late.Client.Panes[index] == PaneStage.Broken, "then it falls");
        ((IScriptWorld)match.Server).ClearField();
        match.Run(0.3);
        Check.That(early.Client.Panes.IsWhole && late.Client.Panes.IsWhole, "whole again in the next round");
    }

    [Test]
    public static void ABlastAroundTheCornerOnlyCracksAWindow()
    {
        using var match = new TestMatch(new GameSettings { MapId = "base:wadi", SpawnProtectionSeconds = 0 });
        TestPlayer player = match.Join("A");
        GameMap map = player.Client.Map;
        int index = Enumerable.Range(0, map.Panes.Count).First(i => !map.Panes[i].IsClear && !map.IsOutside(map.Panes[i].Center));
        MapPane pane = map.Panes[index];
        // On the other side of its wall
        Vector3 behind = pane.Center - (pane.Normal * 1.5f) - new Vector3(0, 0.15f, 0);
        for (int i = 0; i < 2; i++)
        {
            match.Server.Explode(behind, 8.5f, 98, null);
            match.Run(0.3);
            Check.That(player.Client.Panes[index] == PaneStage.Cracked, $"only cracks after blast {i + 1}: {player.Client.Panes[index]}");
        }
    }

    [Test]
    public static void AChargeInsideCracksTheWindowsAroundIt()
    {
        using var match = new TestMatch(new GameSettings { MapId = "base:wadi", SpawnProtectionSeconds = 0 });
        TestPlayer player = match.Join("A");
        GameMap map = player.Client.Map;
        int index = Enumerable.Range(0, map.Panes.Count).First(i => !map.Panes[i].IsClear && !map.IsOutside(map.Panes[i].Center));
        match.Server.Explode(map.Panes[index].Center - (map.Panes[index].Normal * 2.8f), 3, 150, null);
        match.Run(0.3);
        Check.That(player.Client.Panes[index] == PaneStage.Cracked, $"cracks: {player.Client.Panes[index]}");
    }

    [Test]
    public static void ABulletBreaksAWindow()
    {
        using var match = new TestMatch(new GameSettings { MapId = "base:wadi", SpawnProtectionSeconds = 0 });
        TestPlayer player = match.Join("A");
        GameMap map = player.Client.Map;
        IScriptPlayer own = ((IScriptWorld)match.Server).Players[0];
        // A window that somebody can stand in front of and look at straight
        foreach (int index in Enumerable.Range(0, map.Panes.Count))
        {
            MapPane pane = map.Panes[index];
            Vector3 feet = (pane.Center + (pane.Normal * 2)) with { Y = pane.Center.Y - 1.5f };
            if (map.FirstHit(feet, -Vector3.UnitY, 3)?.Distance is not float down || !map.IsFree(PlayerState.BoundsAt(feet - new Vector3(0, down - 0.02f, 0), 1.8f)) || down > 0.7f)
            {
                continue;
            }

            own.Position = feet - new Vector3(0, down - 0.02f, 0);
            own.Give("base:rifle_allround");
            player.Slot = 1;
            player.Yaw = MathF.Atan2(pane.Normal.X, pane.Normal.Z);
            player.Pitch = MathF.Atan2(down - 0.1f, 2);
            match.Run(2);
            player.Buttons = InputButtons.Fire;
            match.Run(1.5);
            Check.That(player.Client.Panes[index] == PaneStage.Broken, $"window {index}: {player.Client.Panes[index]}");
            return;
        }

        throw new InvalidOperationException("no window to stand in front of");
    }

    [Test]
    public static void ABulletBreaksAWindowBeyondTheBorder()
    {
        using var match = new TestMatch(new GameSettings { MapId = "base:arena", SpawnProtectionSeconds = 0 });
        TestPlayer player = match.Join("A");
        GameMap map = player.Client.Map;
        match.Run(1);
        IScriptPlayer own = ((IScriptWorld)match.Server).Players[0];
        Vector3 feet = map.Spawns[0].Position, eye = feet + new Vector3(0, 1.8f - PlayerState.EyeBelowTop, 0);
        int[] seen = [.. Enumerable.Range(0, map.Panes.Count).Where(i => map.IsOutside(map.Panes[i].Center) && map.SeesOutside(eye, map.Panes[i], map.Panes[i].Center))];
        Check.That(seen.Length > 0 && seen.Length < map.Panes.Count, $"some are hidden: {seen.Length} of {map.Panes.Count}");
        int index = seen.MinBy(i => (map.Panes[i].Center - eye).Length());
        Vector3 way = Vector3.Normalize(map.Panes[index].Center - eye);
        own.Position = feet;
        own.Give("base:rifle_allround");
        player.Slot = 1;
        player.Yaw = MathF.Atan2(-way.X, -way.Z);
        player.Pitch = MathF.Asin(way.Y);
        match.Run(2);
        player.Buttons = InputButtons.Fire;
        match.Run(1.5);
        Check.That(player.Client.Panes[index] != PaneStage.Whole, $"window {index} at {map.Panes[index].Center}");
        Check.That(Enumerable.Range(0, map.Panes.Count).All(i => player.Client.Panes[i] == PaneStage.Whole || seen.Contains(i)), "nothing that is hidden");
    }

    [Test]
    public static void HousesBeyondTheBorderStopABullet()
    {
        var outskirts = new Outskirts();
        Vector3 low = new(-100), high = new(100);
        outskirts.Add(new(10, 0, -5), new(10, 6, -5), new(10, 0, 5), low, high);
        Check.That(outskirts.FirstHit(new(-20, 1, -3), Vector3.UnitX, 50) is ( > 29.9f and < 30.1f, { X: < -0.99f }), "a wall far away");
        Check.That(outskirts.FirstHit(new(-20, 1, -3), Vector3.UnitX, 29) is null, "too far");
        Check.That(outskirts.FirstHit(new(-20, 5, 4), Vector3.UnitX, 50) is null, "past its edge");
        Check.That(outskirts.FirstHit(new(0, 1, -13), Vector3.Normalize(new(1, 0, 1)), 50) is ( > 14 and < 14.3f, _), "across the columns");
    }
}
