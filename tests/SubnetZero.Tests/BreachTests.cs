using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Tests;

/// <summary>Walls that can be blown open, and bullets through wood.</summary>
internal static class BreachTests
{
    private static Weapon Of(string id) => TestMatch.BaseContent.Weapons.All.First(weapon => weapon.Id == id) with { DamageKeptPer25m = 1, DamageFalloff = null, Range = 100 };

    /// <summary>A wall in the middle, the only way from one side to the other.</summary>
    private static string Hall(string kind, string material = "base:wall") => $$"""
        "boxes": [
          { "center": [0, -0.5, 0], "size": [20, 1, 20], "material": "base:floor" },
          { "center": [0, 1.5, 0], "size": [20, 3, 0.4], "material": "{{material}}" }
        ],
        "breaches": [ { "kind": "{{kind}}", "center": [2, 1.25, 0], "size": [2.4, 2.5, 0.4] } ],
        "spawns": [ { "position": [0, 0.01, 8], "yaw": 0 }, { "position": [-6, 0.01, 8], "yaw": 0 }, { "position": [0, 0.01, -8], "yaw": 0 } ]
        """;

    private static GameMap Map(string kind) => GameMap.Parse("test:hall", "{" + Hall(kind) + "}");

    [Test]
    public static void HolesAreSimpleShapesInsideOfTheirWallInEveryVariant()
    {
        foreach (BreachKind kind in Enum.GetValues<BreachKind>())
        {
            for (int variant = 0; variant < Breach.Variants; variant++)
            {
                var wall = new Breach(kind, new Aabb(new Vector3(-1.2f, 0, -0.2f), new Vector3(1.2f, 2.5f, 0.2f)), variant);
                var ceiling = new Breach(kind, new Aabb(new Vector3(-1.2f, 3, -1), new Vector3(1.2f, 3.3f, 1)), variant);
                foreach (Breach breach in new[] { wall, ceiling })
                {
                    foreach (BreachStage stage in Enum.GetValues<BreachStage>().Where(stage => stage != BreachStage.Whole))
                    {
                        (Vector2 middle, IReadOnlyList<Vector2> line) = breach.Outline(stage);
                        float turned = 0;
                        for (int i = 0; i < line.Count; i++)
                        {
                            Vector2 a = line[i] - middle, b = line[(i + 1) % line.Count] - middle;
                            float turn = MathF.Atan2((a.X * b.Y) - (a.Y * b.X), Vector2.Dot(a, b));
                            Check.That(turn > -0.001f, $"{kind} {variant} {stage}: the line only goes one way around the middle, {turn} at {i}");
                            turned += turn;
                            Check.That(MathF.Abs(line[i].X) <= breach.HalfSize.X + 0.001f && MathF.Abs(line[i].Y) <= breach.HalfSize.Y + 0.001f, $"{kind} {variant} {stage}: inside of the wall, {line[i]}");
                        }

                        Check.Near(turned, MathF.Tau, 0.01f, $"{kind} {variant} {stage}: once around");
                    }
                }

                // Somebody can stand in the open hole, but not in the small one.
                Check.That(Fits(BreachStage.Open, 3), $"{kind} {variant}: wide and high enough");
                Check.That(Fits(BreachStage.Wide, 5) && Fits(BreachStage.Full, 7), $"{kind} {variant}: the larger ones give more room");
                Check.That(Area(BreachStage.Open) < Area(BreachStage.Full) * 0.7f && Area(BreachStage.Wide) < Area(BreachStage.Full) * 0.85f && Area(BreachStage.Wide) > Area(BreachStage.Open) * 1.2f, $"{kind} {variant}: three sizes, {Area(BreachStage.Open)}, {Area(BreachStage.Wide)} and {Area(BreachStage.Full)}");
                Check.That(!Fits(BreachStage.Cracked, 1), $"{kind} {variant}: too small for a body");

                float Area(BreachStage stage) => wall.Openings(stage).Sum(part => (part.Max.X - part.Min.X) * (part.Max.Y - part.Min.Y));

                // At so many places side by side
                bool Fits(BreachStage stage, int places)
                {
                    GameMap map = GameMap.Parse("test:hall", $$"""{ "boxes": [ { "center": [0, 1.5, 0], "size": [8, 3, 0.4], "material": "a" } ], "breaches": [ { "kind": "{{kind}}", "variant": {{variant}}, "center": [0, 1.25, 0], "size": [2.4, 2.5, 0.4] } ], "spawns": [ { "position": [0, 0, 3], "yaw": 0 } ] }""").WithStages([(byte)stage]);
                    return Enumerable.Range(-(places / 2), places).Any(step => !map.IsFree(PlayerState.BoundsAt(new Vector3(step * 0.085f, 0.01f, 0), PlayerState.StandingHeight))) is false;
                }
            }
        }
    }

    [Test]
    public static void AnOpenedMapKeepsEverythingElseAndTheOldOneStaysWhole()
    {
        GameMap whole = Map("concrete");
        GameMap open = whole.WithStages([2]);
        Check.That(open != whole && open.Original == whole && whole.Original == whole && open.WithStages([0]) == whole, "both states belong to the same map");
        Check.That(whole.Boxes.Count == 2 && open.Boxes.Count > 2, "only the open one has more boxes");
        Check.That(open.EdgeMin == whole.EdgeMin && open.EdgeMax == whole.EdgeMax && open.Spawns == whole.Spawns, "border and starting points stay");
        Check.That(!whole.IsFreeLine(new Vector3(2, 1.2f, 3), new Vector3(0, 0, -6)) && open.IsFreeLine(new Vector3(2, 1.2f, 3), new Vector3(0, 0, -6)), "one can look through the hole");
        // Beside the hole nothing changes.
        for (float x = -9.9f; x < 10; x += 0.37f)
        {
            for (float y = 0.05f; y < 3; y += 0.23f)
            {
                bool near = MathF.Abs(x - 2) < 1.21f && y < 2.51f;
                Check.That(near || !open.IsFreeLine(new Vector3(x, y, 3), new Vector3(0, 0, -6)), $"the wall still stands at {x}, {y}");
            }
        }

        Check.That(new NavGrid(whole).FindPath(new Vector3(0, 0, 5), new Vector3(0, 0, -5)) is null || new NavGrid(whole).Places.Count > 0, "there may be no way before");
        Check.That(new NavGrid(open).FindPath(new Vector3(0, 0, 5), new Vector3(0, 0, -5)) is { Count: > 1 } path && path.Exists(corner => MathF.Abs(corner.X - 2) < 1.2f && MathF.Abs(corner.Z) < 1.5f), "bots find the way through");
    }

    [Test]
    public static void ExplosionsOpenAWallInTwoStepsForEverybody()
    {
        using var match = new TestMatch(new GameSettings { MapId = "test:hall", SpawnProtectionSeconds = 0 }, Content(Hall("concrete")));
        TestPlayer early = match.Join("A");
        Blow(new Vector3(2, 0.5f, 0.6f));
        Check.That(early.Client.Map.Stages is [1], "the first grenade leaves cracks");
        Check.That(!early.Client.Map.IsFree(PlayerState.BoundsAt(new Vector3(2, 0.01f, 0), PlayerState.StandingHeight)), "nobody gets through yet");
        Blow(new Vector3(2, 0.5f, 0.6f));
        Check.That(early.Client.Map.Stages is [2], "the second one opens it");
        TestPlayer late = match.Join("B");
        match.Run(0.5);
        Check.That(late.Client.Map.Stages is [2], "whoever comes later sees the hole, too");
        // Walks through it, and server and client agree all the time.
        IScriptPlayer own = ((IScriptWorld)match.Server).Players[0];
        own.Position = new Vector3(2, 0.01f, 2.5f);
        match.Run(0.5);
        float before = early.Client.LargestCorrection;
        early.Buttons = InputButtons.Forward;
        match.Run(1.2);
        early.Buttons = InputButtons.None;
        match.Run(0.3);
        Check.That(MathF.Abs(early.Client.State.Position.Z) > 1 && own.Position.Z * 2.5f < 0, $"on the other side: {own.Position}");
        Check.Near(early.Client.LargestCorrection, before, 0.02f, "correction");
        own.Position = new Vector3(2, 0.01f, 0.05f);
        match.Run(0.3);
        ((IScriptWorld)match.Server).ClearField();
        match.Run(0.5);
        Check.That(early.Client.Map.Stages.Count == 0 && early.Client.Map == early.Client.Map.Original, "whole again in the next round");
        Check.That(early.Client.Map.IsFree(PlayerState.BoundsAt(own.Position, PlayerState.StandingHeight)) && own.Position.Z is > 0.3f and < 1.2f, $"nobody is stuck in the wall: {own.Position}");
        Check.Near(early.Client.State.Position.Z, own.Position.Z, 0.05f, "the player sees the same");

        void Blow(Vector3 place)
        {
            match.Server.Explode(place, 8.5f, 98, null);
            match.Run(0.3);
        }
    }

    [Test]
    public static void MoreAndStrongerExplosionsMakeTheHoleLarger()
    {
        using var match = new TestMatch(new GameSettings { MapId = "test:hall", SpawnProtectionSeconds = 0 }, Content(Hall("brick")));
        TestPlayer early = match.Join("A");
        List<byte> seen = [];
        for (int i = 0; i < 5; i++)
        {
            match.Server.Explode(new Vector3(2, 0.5f, 0.6f), 8.5f, 98, null);
            match.Run(0.3);
            seen.Add(early.Client.Map.Stages[0]);
        }

        Check.That(seen is [1, 2, 3, 4, 4], $"every grenade does something until nothing is left: {string.Join(' ', seen)}");
        TestPlayer late = match.Join("B");
        match.Run(0.5);
        Check.That(late.Client.Map.Stages is [4] && late.Client.Map.Boxes.Count == early.Client.Map.Boxes.Count, "whoever comes later sees the same size");
        ((IScriptWorld)match.Server).ClearField();
        match.Run(0.3);
        match.Server.Explode(new Vector3(2, 0.5f, 0.6f), 8.5f, 400, null);
        match.Run(0.3);
        Check.That(early.Client.Map.Stages is [4], "one huge explosion takes all of it at once");
    }

    [Test]
    public static void APotRightBehindTheWallBreaksWithIt()
    {
        string hall = Hall("sheet").Replace("\"boxes\": [", "\"decor\": [ { \"type\": \"base:jar_small\", \"position\": [2, 0, -0.5] }, { \"type\": \"base:jar_small\", \"position\": [2, 0, -3] } ], \"boxes\": [");
        using var match = new TestMatch(new GameSettings { MapId = "test:hall" }, Content(hall));
        TestPlayer player = match.Join("A");
        match.Server.Explode(new Vector3(2, 0.5f, 0.6f), 8.5f, 98, null);
        match.Run(0.3);
        Check.That(player.Client.Map.Stages is [2], "the wall is open");
        Check.That(player.Client.Decor[0].Gone, "the pot behind it is broken for everybody");
        Check.That(!player.Client.Decor[1].Gone, "the one further away still stands");
    }

    [Test]
    public static void OtherWallsShieldAWallAndTheHostCanSwitchItOff()
    {
        using (var match = new TestMatch(new GameSettings { MapId = "test:hall", BreakableWalls = false }, Content(Hall("sheet"))))
        {
            TestPlayer player = match.Join("A");
            match.Server.Explode(new Vector3(2, 0.5f, 0.6f), 8.5f, 500, null);
            match.Run(0.3);
            Check.That(player.Client.Map.Stages.Count == 0, "nothing breaks if the host does not want it");
        }

        using (var match = new TestMatch(new GameSettings { MapId = "test:hall", ModeId = "base:prop_hunt" }, Content(Hall("sheet"))))
        {
            TestPlayer player = match.Join("A");
            match.Server.Explode(new Vector3(2, 0.5f, 0.6f), 8.5f, 500, null);
            match.Run(0.3);
            Check.That(player.Client.Map.Stages.Count == 0, "nothing breaks in prop hunt");
        }

        string shielded = Hall("sheet").Replace("\"breaches\"", "\"unused\": 0, \"breaches\"").Replace("\"boxes\": [", "\"boxes\": [ { \"center\": [2, 1.5, 1], \"size\": [8, 3, 0.2], \"material\": \"base:wall\" },");
        using var other = new TestMatch(new GameSettings { MapId = "test:hall" }, Content(shielded));
        TestPlayer guest = other.Join("A");
        other.Server.Explode(new Vector3(2, 0.5f, 2), 8.5f, 500, null);
        other.Run(0.3);
        Check.That(guest.Client.Map.Stages.Count == 0, "an explosion does not reach through another wall");
        other.Server.Explode(new Vector3(2, 0.5f, 0.5f), 8.5f, 98, null);
        other.Run(0.3);
        Check.That(guest.Client.Map.Stages is [2], "one grenade is enough for sheet metal");
    }

    [Test]
    public static void BulletsPassWoodWithLoss()
    {
        ModContent content = Content("""
            "boxes": [ { "center": [0, -0.5, 0], "size": [20, 1, 20], "material": "base:floor" }, { "center": [0, 0.6, 0], "size": [1.2, 1.2, 1.2], "material": "base:crate" }, { "center": [4, 0.6, 0], "size": [1.2, 1.2, 1.2], "material": "base:concrete" } ],
            "spawns": [ { "position": [0, 0.01, 8], "yaw": 0 } ]
            """);
        GameMap map = content.Maps["test:hall"];
        PlayerPose[] behind = [new(1, new Vector3(0, 0, -2), false), new(2, new Vector3(4, 0, -2), false)];
        TraceResult rifle = Shoot("base:rifle_allround", 0);
        Check.That(rifle.PlayerId == 1, "a rifle shoots through a wooden crate");
        Weapon weapon = Of("base:rifle_allround");
        float free = HitTest.Trace(map, new Vector3(0, 1.0f, -1), -Vector3.UnitZ, weapon, behind).Damage;
        Check.That(rifle.Damage < free * 0.85f && rifle.Damage > free * 0.5f, $"with loss: {rifle.Damage} of {free}");
        Check.That(Shoot("base:smg_fast", 0).PlayerId == 0, "a small bullet stays in it");
        Check.That(Shoot("base:rifle_allround", 4).PlayerId == 0, "and nothing gets through as much concrete");

        TraceResult Shoot(string id, float x) => HitTest.Trace(map, new Vector3(x, 1.0f, 3), -Vector3.UnitZ, Of(id), behind);
    }

    [Test]
    public static void WoodCanBeShotToPieces()
    {
        using var match = new TestMatch(new GameSettings { MapId = "test:hall", SpawnProtectionSeconds = 0 }, Content(Hall("wood", "base:crate")));
        TestPlayer player = match.Join("A");
        IScriptPlayer own = ((IScriptWorld)match.Server).Players[0];
        own.Position = new Vector3(2, 0.01f, 5);
        own.Give("base:mg_medium");
        player.Slot = 1;
        match.Run(2);
        player.Buttons = InputButtons.Fire;
        match.Run(6);
        Check.That(player.Client.Map.Stages is [> 0], "many bullets break planks");
    }

    [Test]
    public static void BotsUseTheNewWay()
    {
        using var match = new TestMatch(new GameSettings { MapId = "test:hall", SpawnProtectionSeconds = 0, Bots = 2 }, Content(Hall("sheet")));
        match.Join("A");
        match.Run(3);
        match.Server.Explode(new Vector3(2, 0.5f, 0.6f), 8.5f, 98, null);
        bool through = false;
        for (int i = 0; i < 400 && !through; i++)
        {
            match.Run(0.1);
            through = ((IScriptWorld)match.Server).Players.Any(player => player.IsBot && MathF.Abs(player.Position.X - 2) < 1.2f && MathF.Abs(player.Position.Z) < 0.25f);
        }

        Check.That(through, "a bot walks through the hole");
    }

    [Test]
    public static void BreakableWallsOfTheMapsFitTheirWalls()
    {
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values)
        {
            foreach ((int i, BreachStage size) in Enumerable.Range(0, map.Breaches.Count).SelectMany(i => Enumerable.Range((int)BreachStage.Open, (int)map.Breaches[i].Largest - 1).Select(size => (i, (BreachStage)size))))
            {
                Breach breach = map.Breaches[i];
                string place = $"{map.Id} {i} {size} at {breach.Center}";
                byte[] stages = new byte[map.Breaches.Count];
                stages[i] = (byte)size;
                GameMap open = map.WithStages(stages);
                Vector3 way = Vector3.Zero;
                way[breach.Axis] = 1;
                float reach = breach.HalfDepth + 0.05f;
                Check.That(!map.IsFreeLine(breach.Center - (way * reach), way * reach * 2), $"{place}: there is a wall");
                Check.That(open.IsFreeLine(breach.Center - (way * reach), way * reach * 2), $"{place}: and then a hole");
                if (!breach.IsCeiling)
                {
                    foreach (float side in new[] { -1f, 0, 1 })
                    {
                        Vector3 middle = breach.ToMap(new Vector2(breach.Outline(size).Middle.X, 0), 0);
                        Vector3 feet = (middle + (way * side * (breach.HalfDepth + 0.42f))) with { Y = breach.Bounds.Min.Y + 0.02f };
                        Check.That(open.IsFree(PlayerState.BoundsAt(feet, PlayerState.StandingHeight)), $"{place}: free place to walk through, side {side}");
                        Check.That(!open.IsFree(PlayerState.BoundsAt(feet - new Vector3(0, 0.3f, 0), PlayerState.StandingHeight)), $"{place}: with ground below, side {side}");
                    }

                    // The plaster breaks off further than the hole. A thin rest of the wall beside it would hang in the air, no rest at all is fine.
                    Vector3 along = breach.Axis == 0 ? Vector3.UnitZ : Vector3.UnitX;
                    foreach (float side in new[] { -1f, 1 })
                    {
                        bool HasWall(float further) => !map.IsFreeLine(breach.Center + (along * side * (breach.HalfSize.X + further)) - (way * reach), way * reach * 2);
                        Check.That(HasWall(0.09f) || !HasWall(-0.09f), $"{place}: enough wall beside the hole, side {side}");
                    }
                }
            }
        }
    }

    /// <summary>Holes open new ways, but none of them ends in the air, above all not above the deep shaft of the tower.</summary>
    [Test]
    public static void WaysThroughHolesAlwaysHaveGroundBelow()
    {
        foreach (string id in new[] { "base:pegelturm", "base:borgo", "base:freight_yard", "base:skigebiet", "base:flugzeughalle", "base:uboot" })
        {
            GameMap whole = TestMatch.BaseContent.Maps[id];
            GameMap open = whole.WithStages([.. whole.Breaches.Select(_ => (byte)2)]);
            NavGrid grid = new(open), before = new(whole);
            int through = 0;
            foreach (Breach breach in whole.Breaches)
            {
                Vector3 way = Vector3.Zero;
                way[breach.Axis] = 1;
                Vector3 side = way * (breach.HalfDepth + (breach.IsCeiling ? 1 : 1.6f));
                Vector3 feet = breach.IsCeiling ? breach.Center : breach.Center with { Y = breach.Bounds.Min.Y };
                foreach (SpawnPoint spawn in whole.Spawns)
                {
                    Follow(grid.FindPath(spawn.Position, feet + side));
                    Follow(grid.FindPath(feet - side, spawn.Position));
                }

                if (!breach.IsCeiling && grid.FindPath(feet - side, feet + side) is List<Vector3> direct)
                {
                    Follow(direct);
                    through += Length(direct) < Length(before.FindPath(feet - side, feet + side) ?? [Vector3.Zero, new Vector3(1000, 0, 0)]) - 1 ? 1 : 0;
                }
            }

            Check.That(through > whole.Breaches.Count(breach => !breach.IsCeiling) / 2, $"{id}: {through} holes are a shorter way");

            void Follow(List<Vector3>? path)
            {
                for (int i = 1; i < (path?.Count ?? 0); i++)
                {
                    Vector3 step = path![i] - path[i - 1];
                    for (float share = 0; share <= 1; share += 0.2f / MathF.Max(step.Length(), 0.2f))
                    {
                        Vector3 place = path[i - 1] + (step * share) + new Vector3(0, 0.6f, 0);
                        var body = new Vector3(PlayerState.HalfWidth, 0, PlayerState.HalfWidth);
                        // Where a long way ends on a stair its line runs a little below the floor.
                        Check.That(!open.IsFree(new Aabb(place - body - new Vector3(0, 3.9f, 0), place + body + new Vector3(0, 0.9f, 0))), $"{id}: ground below {place} on the way from {path[0]} to {path[^1]}");
                    }
                }
            }
        }

        static float Length(List<Vector3> path) => path.Zip(path.Skip(1), Vector3.Distance).Sum();
    }

    private static ModContent Content(string map)
    {
        using var mods = new TestMods();
        return mods.Add("test", ("maps/hall.json", "{ \"id\": \"test:hall\", " + map + " }")).Load("test");
    }
}
