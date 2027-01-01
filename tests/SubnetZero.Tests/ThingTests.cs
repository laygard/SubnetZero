using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Large crates, vehicles, parasols and fences that explosions push around.</summary>
public static class ThingTests
{
    private static readonly string[] m_Maps = ["arena", "borgo", "fischerdorf", "freibad", "freight_yard", "karawanserei", "pegelturm", "power_plant", "range", "switch", "testhall", "wadi"];

    private static GameMap Map(string name) => TestMatch.BaseContent.Maps[$"base:{name}"];

    /// <summary>What a frag grenade does that lies on the ground right beside a thing.</summary>
    internal static ThingPush Blast(GameMap map, int index, float turn, float meters = 0.6f)
    {
        MapThing thing = map.Things[index];
        Vector3 way = new(MathF.Cos(turn), 0, MathF.Sin(turn)), half = thing.Size / 2, middle = (thing.Bounds.Min + thing.Bounds.Max) / 2;
        float edge = MathF.Min(half.X / MathF.Max(1e-3f, MathF.Abs(way.X)), half.Z / MathF.Max(1e-3f, MathF.Abs(way.Z)));
        Vector3 origin = (middle - (way * (edge + meters))) with { Y = thing.Bounds.Min.Y + 0.2f };
        return ThingBlast.On(thing, thing.Home, index, origin, 8.5f, 120)!.Value;
    }

    [Test]
    public static void EveryMapHasLargeThings()
    {
        foreach (string name in m_Maps)
        {
            GameMap map = Map(name);
            Check.That(map.Things.Count > 0, $"{name}: something large to push");
            foreach (MapThing thing in map.Things)
            {
                Check.That(thing.Shape.Kilos > 20 && (thing.Kind is ThingKind.Fence or ThingKind.Foot) == (thing.Boxes.Count == 0), $"{name}: weight and collision of {thing.Kind} at {thing.Pivot}");
            }

            Check.That(map.Things.Count(thing => thing.Kind == ThingKind.Vehicle) == map.Fixtures.Count, $"{name}: every vehicle is one of them");
            Console.WriteLine($"    {name}: {string.Join(", ", map.Things.GroupBy(thing => thing.Kind).Select(group => $"{group.Count()} {group.Key}"))}");
        }
    }

    [Test]
    public static void ThingsStandStillWithoutAPush()
    {
        foreach (string name in m_Maps)
        {
            GameMap map = Map(name);
            for (int i = 0; i < map.Things.Count; i++)
            {
                TumblePath path = ThingField.Fall(map, [], i, Vector3.Zero, Vector3.Zero, float.NegativeInfinity);
                if (path.IsLost || path.Farthest > 0.05f)
                {
                    Console.WriteLine($"    {name}: {map.Things[i].Kind} {i} at {map.Things[i].Pivot} moves {path.Farthest:0.00} m on its own, lost {path.IsLost}");
                }
            }
        }
    }

    [Test]
    public static void BlastsMoveThingsAndCloseNoWay()
    {
        System.Threading.Tasks.Parallel.ForEach(m_Maps, new() { MaxDegreeOfParallelism = 4 }, name =>
        {
            GameMap map = Map(name);
            var watch = Stopwatch.StartNew();
            var before = new NavGrid(map);
            double grid = watch.Elapsed.TotalMilliseconds;
            List<ThingPlace> ends = [];
            GameMap now = map;
            Dictionary<ThingKind, (int All, int Moved, float Meters, float Far, int Turned)> seen = [];
            double longest = 0;
            for (int i = 0; i < map.Things.Count; i++)
            {
                watch.Restart();
                ThingPlan plan = ThingPlan.Make(map, ends, [Blast(map, i, i * 1.3f)], before, float.NegativeInfinity);
                longest = Math.Max(longest, watch.Elapsed.TotalMilliseconds);
                (int all, int moved, float meters, float far, int turned) = seen.GetValueOrDefault(map.Things[i].Kind);
                bool goes = plan.Ways.Count > 0;
                float way = goes ? Vector3.Distance(plan.Ways[0].Path.End.Center, map.Things[i].Pivot) : 0;
                if (way < 0.6f)
                {
                    Console.WriteLine($"    {name}: {map.Things[i].Kind} {i} at {map.Things[i].Pivot} only went {way:0.00} m, {map.Things[i].Shape.Kilos:0} kg");
                }

                float up = goes ? Vector3.Transform(Vector3.UnitY, plan.Ways[0].EndTurn).Y : 1;
                seen[map.Things[i].Kind] = (all + 1, moved + (goes ? 1 : 0), meters + way, MathF.Max(far, way), turned + (up < 0.7f ? 1 : 0));
                ends = [.. plan.Ends];
                now = plan.Map;
            }

            (int lost, int traps) = new NavGrid(now).CompareWith(before);
            Console.WriteLine($"    {name}: grid {grid:0} ms, longest plan {longest:0} ms, boxes {map.Boxes.Count} to {now.Boxes.Count}, lost {lost}: {string.Join(", ", seen.Select(entry => $"{entry.Key} {entry.Value.Moved}/{entry.Value.All} moved {entry.Value.Meters / Math.Max(1, entry.Value.Moved):0.0} m, up to {entry.Value.Far:0.0}, {entry.Value.Turned} fell over"))}");
            Check.That(traps == 0, $"{name}: nobody can get stuck");
            foreach (SpawnPoint spawn in map.Spawns)
            {
                Aabb body = PlayerState.BoundsAt(spawn.Position + new Vector3(0, 0.02f, 0), PlayerState.StandingHeight);
                Check.That(now.IsFree(body) || !map.IsFree(body), $"{name}: the start at {spawn.Position} stays free");
            }
        });
    }

    [Test]
    public static void HardlyAnythingStaysWhereItIs()
    {
        int all = 0, stay = 0;
        System.Threading.Tasks.Parallel.ForEach(m_Maps, new() { MaxDegreeOfParallelism = 4 }, name =>
        {
            GameMap map = Map(name);
            var before = new NavGrid(map);
            for (int i = 0; i < map.Things.Count; i++)
            {
                MapThing thing = map.Things[i];
                // A grenade lands where there is room for it.
                foreach (Vector3 origin in new Vector3[] { new(1, 0, 0), new(-1, 0, 0), new(0, 0, 1), new(0, 0, -1) }.Select(way => ((thing.Bounds.Min + thing.Bounds.Max) / 2) + (way * ((thing.Size / 2) + new Vector3(0.5f))))
                    .Where(place => map.IsFree(new Aabb(place - new Vector3(0.1f), place + new Vector3(0.1f))) && (thing.Kind is ThingKind.Fence or ThingKind.Foot || !map.IsOutside(place))).Take(2))
                {
                    if (ThingBlast.On(thing, thing.Home, i, origin, 8.5f, 98) is not ThingPush push)
                    {
                        continue;
                    }

                    ThingPlan plan = ThingPlan.Make(map, [], [push], before, float.NegativeInfinity);
                    float way = plan.Ways.Count > 0 ? Vector3.Distance(plan.Ways[0].Path.End.Center, thing.Pivot) : 0;
                    System.Threading.Interlocked.Increment(ref all);
                    if (way < 0.6f)
                    {
                        System.Threading.Interlocked.Increment(ref stay);
                        Console.WriteLine($"    {name}: {thing.Kind} {i} at {thing.Pivot}, {thing.Shape.Kilos:0} kg, only goes {way:0.00} m, pushed with {push.Velocity} from {origin}");
                    }
                }
            }
        });
        Console.WriteLine($"    {stay} of {all} pushes hardly move anything");
        Check.That(stay * 15 < all, "nearly everything flies away");
    }

    /// <summary>Fences stand in the invisible border, so an explosion has to reach them through it.</summary>
    [Test]
    public static void FencesFlyFromAnExplosionInsideTheMap()
    {
        int seen = 0;
        System.Threading.Tasks.Parallel.ForEach(m_Maps, new() { MaxDegreeOfParallelism = 4 }, name =>
        {
            GameMap map = Map(name);
            for (int i = 0; i < map.Things.Count; i++)
            {
                MapThing thing = map.Things[i];
                if (thing.Kind is not (ThingKind.Fence or ThingKind.Foot))
                {
                    continue;
                }

                // Where a grenade comes to rest, one to three meters before it.
                Vector3 middle = (thing.Bounds.Min + thing.Bounds.Max) / 2, body = new(0.15f);
                Vector3[] places = [.. Enumerable.Range(0, 48).Select(step => (Turn: step * MathF.Tau / 16, Far: 1.3f + (step / 16 * 0.8f)))
                    .Select(at => new Vector3(middle.X + (MathF.Cos(at.Turn) * at.Far), 0.2f, middle.Z + (MathF.Sin(at.Turn) * at.Far)))
                    .Where(place => !map.IsOutside(place) && map.IsFree(new Aabb(place - body, place + body)))];
                if (places.Length == 0)
                {
                    continue;
                }

                System.Threading.Interlocked.Increment(ref seen);
                Check.That(places.Any(origin => map.IsOpenTo(thing, thing.Home, origin, ThingBlast.NearestPoint(thing, thing.Home, origin), 0.05f)
                    && ThingBlast.On(thing, thing.Home, i, origin, 8.5f, 98) is ThingPush push
                    && ThingPlan.Make(map, [], [push], null, float.NegativeInfinity).Ways is [var way, ..] && Vector3.Distance(way.Path.End.Center, thing.Pivot) > 0.3f), $"{name}: {thing.Kind} {i} at {thing.Pivot} moves");
            }
        });
        Check.That(seen > 60, $"{seen} fences and feet were within reach");
    }

    [Test]
    public static void AWallStillCoversWhatIsBehindIt()
    {
        GameMap map = Map("power_plant");
        int car = Enumerable.Range(0, map.Things.Count).First(index => map.Things[index].Kind == ThingKind.Vehicle && Vector3.Distance(map.Things[index].Pivot, new Vector3(-16.1f, 0.55f, -12.5f)) < 0.2f);
        MapThing thing = map.Things[car];
        bool IsOpen(Vector3 origin) => map.IsOpenTo(thing, thing.Home, origin, ThingBlast.NearestPoint(thing, thing.Home, origin), 0.05f);
        Check.That(!IsOpen(new Vector3(-12, 0.7f, -12.5f)), "the house is in between");
        Check.That(IsOpen(new Vector3(-18.5f, 0.7f, -12.5f)), "the street is open");
    }

    [Test]
    public static void ACrateDoesNotHoldDownTheOneBelow()
    {
        int seen = 0;
        foreach (string name in m_Maps)
        {
            GameMap map = Map(name);
            var before = new NavGrid(map);
            ThingPlace[] home = [.. map.Things.Select(_ => new ThingPlace(ThingWhere.Home))];
            for (int i = 0; i < map.Things.Count; i++)
            {
                MapThing thing = map.Things[i];
                int[] load = [.. ThingField.LoadOf(map, home, i)];
                if (thing.Kind != ThingKind.Crate || load.Length == 0)
                {
                    continue;
                }

                seen++;
                float farthest = 0;
                foreach (Vector3 way in new Vector3[] { new(1, 0, 0), new(-1, 0, 0), new(0, 0, 1), new(0, 0, -1) })
                {
                    Vector3 origin = (((thing.Bounds.Min + thing.Bounds.Max) / 2) + (way * ((thing.Size / 2) + new Vector3(0.7f)))) with { Y = thing.Bounds.Min.Y + 0.2f };
                    if (!map.IsFree(new Aabb(origin - new Vector3(0.1f), origin + new Vector3(0.1f))) || ThingBlast.On(thing, thing.Home, i, origin, 8.5f, 98) is not ThingPush push)
                    {
                        continue;
                    }

                    ThingPlan plan = ThingPlan.Make(map, [], [push], before, float.NegativeInfinity);
                    farthest = MathF.Max(farthest, plan.Ends[i].Where == ThingWhere.Moved ? Vector3.Distance(plan.Ends[i].Pose.Center, thing.Pivot) : 0);
                    foreach (int upper in load)
                    {
                        bool moved = plan.Ends[i].Where == ThingWhere.Moved, fell = plan.Ends[upper].Where == ThingWhere.Moved;
                        Check.That(!moved || fell || Vector3.Distance(plan.Ends[i].Pose.Center, thing.Pivot) < 0.3f, $"{name}: {upper} does not hang in the air above {i}");
                        Check.That(!fell || ThingField.Intersect(thing, moved ? plan.Ends[i].Pose : thing.Home, plan.Ends[upper].Pose.Center, Vector3.UnitY) is not 0f, $"{name}: {upper} does not end inside of {i}");
                    }
                }

                Console.WriteLine($"    {name}: crate {i} at {thing.Pivot} below {string.Join(", ", load)} goes {farthest:0.0} m");
                Check.That(farthest > 0.5f, $"{name}: crate {i} at {thing.Pivot} moves although something stands on it");
            }
        }

        Check.That(seen > 2, "there are stacks");
    }

    [Test]
    public static void AnExplosionPushesCratesAndCarsForEverybody()
    {
        using TestMatch match = Yard();
        TestPlayer early = match.Join("A"), other = match.Join("B", delayMs: 40, jitterMs: 10);
        ThingField field = match.Server.LargeThings;
        match.Server.Explode(new Vector3(6, 0.1f, 1.6f), 8.5f, 120, null);
        match.Server.Explode(new Vector3(-7.6f, 0.1f, 1), 8.5f, 160, null);
        match.RunUntil(() => field.AnyMoving, 3, "something moves");
        Check.That(match.Server.CurrentMap.IsFree(new Aabb(new Vector3(5.8f, 0.3f, -0.2f), new Vector3(6.2f, 0.8f, 0.2f))), "nobody collides with what flies");
        // Exactly where the lower crate is going to land
        IScriptPlayer own = ((IScriptWorld)match.Server).Players[0];
        own.Position = field[0].End.Pose.Center with { Y = 0.02f };
        Settle(match);
        match.Run(0.4);
        for (int i = 0; i < field.Count; i++)
        {
            Console.WriteLine($"    {field[i].Thing.Kind} went {Vector3.Distance(field[i].Pose.Center, field[i].Thing.Pivot):0.0} m, up is {Vector3.Transform(Vector3.UnitY, field[i].Pose.Turn).Y:0.00}, {field[i].Hits.Count} dents, tires {field[i].FlatTires}");
            Check.That(field[i].WasPushed, $"{field[i].Thing.Kind} {i} was pushed");
        }

        TestPlayer late = match.Join("C");
        match.Run(0.4);
        foreach (TestPlayer player in new[] { early, other, late })
        {
            Agree(match, player);
        }

        Check.That(match.Server.CurrentMap.IsFree(PlayerState.BoundsAt(own.Position, PlayerState.StandingHeight)), $"nobody is stuck inside: {own.Position}");
        Check.Near(early.Client.State.Position.X, own.Position.X, 0.05f, "the player sees the same");
        Check.That(field[2].FlatTires != 0 && field[2].Hits.Count > 0, "the explosion bursts a tire and leaves a dent");
        int pane = Enumerable.Range(0, match.Server.DecorPieces.Count).First(i => match.Server.DecorPieces[i].Type.Outside is not null);
        Check.That(match.Server.DecorPieces[pane].Position != match.Server.DecorPieces[pane].Home && Vector3.Distance(match.Server.DecorPieces[pane].Position, late.Client.Decor[pane].Position) < 0.01f, "its windows go along");

        ((IScriptWorld)match.Server).ClearField();
        match.Run(0.4);
        Check.That(match.Server.CurrentMap == match.Server.CurrentMap.Original && early.Client.Map == early.Client.Map.Original && field[2].FlatTires == 0, "everything is back in the next round");
        Check.That(!Enumerable.Range(0, field.Count).Any(i => early.Client.Things[i].WasPushed) && early.Client.Decor[pane].Position == early.Client.Decor[pane].Home, "for the guests as well");
    }

    [Test]
    public static void InPropHuntLargeThingsStayFixed()
    {
        using TestMatch match = Yard(new GameSettings { ModeId = "base:prop_hunt" });
        TestPlayer player = match.Join("A", waits: true);
        match.Join("B", waits: true);
        match.Server.Explode(new Vector3(6, 0.1f, 1.6f), 8.5f, 200, null);
        match.Server.Explode(new Vector3(-7.6f, 0.1f, 1), 8.5f, 200, null);
        match.Run(0.6);
        Check.That(match.Server.ThingsAreStill && match.Server.CurrentMap == match.Server.CurrentMap.Original, "the server moves nothing");
        Check.That(Enumerable.Range(0, 3).All(i => !player.Client.Things[i].WasPushed && player.Client.Things[i].Hits.Count + player.Client.Things[i].FlatTires + match.Server.LargeThings[i].Damage == 0), "no push, no dent and no flat tire");
    }

    [Test]
    public static void BulletsTakeTheAirOutOfATire()
    {
        using TestMatch match = Yard();
        TestPlayer player = DecorTests.Shooter(match, "base:pistol_standard", 0);
        IScriptPlayer own = ((IScriptWorld)match.Server).Players[0];
        // To the side of the car. The front wheel is 1.21 m before its middle.
        own.Position = new Vector3(0, 0.01f, -1.21f);
        player.Yaw = MathF.PI / 2;
        match.Run(0.3);
        player.Pitch = -MathF.Atan2(player.Client.State.EyePosition.Y - 0.3f, 5.27f);
        for (int i = 0; i < 3; i++)
        {
            DecorTests.Fire(match, player);
            match.Run(0.4);
        }

        Check.That(match.Server.LargeThings[2].FlatTires == 0, "the rim holds");
        player.Pitch = -MathF.Atan2(player.Client.State.EyePosition.Y - 0.07f, 5.27f);
        for (int i = 0; i < 4; i++)
        {
            DecorTests.Fire(match, player);
            match.Run(0.4);
        }

        Check.That(BitOperations.PopCount(match.Server.LargeThings[2].FlatTires) == 1 && player.Client.Things[2].FlatTires == match.Server.LargeThings[2].FlatTires, $"one tire is flat: {match.Server.LargeThings[2].FlatTires}");
    }

    [Test]
    public static void AVehicleSmokesThenBurnsAndIsTheSameForEverybody()
    {
        using TestMatch match = Yard();
        TestPlayer early = match.Join("A");
        ThingPiece car = match.Server.LargeThings[2];
        VehicleStage Stage() => car.StageAt(match.Server.Tick / (double)match.Server.Settings.TickRate);
        void Explode()
        {
            Vector3 center = car.Pose.Center;
            match.Server.Explode(new Vector3(center.X + 1.3f, 0.3f, center.Z), 8.5f, 98, null);
            match.Run(0.3);
            Settle(match);
        }

        Check.That(Stage() == VehicleStage.Whole, "nothing has happened yet");
        Explode();
        Check.That(Stage() == VehicleStage.Damaged && car.Damage is > 0.1f and < ThingPiece.SmokesFrom, $"one grenade only damages it: {car.Damage}");
        List<VehicleStage> seen = [];
        for (int i = 0; i < 9 && car.BurnsFrom is null; i++)
        {
            Explode();
            seen.Add(Stage());
        }

        Check.That(seen.Count is >= 2 and <= 6 && seen[^1] == VehicleStage.Burning && seen.Contains(VehicleStage.Smoking), $"it smokes before it burns: {string.Join(", ", seen)}");
        Check.That(car.FlatTires == 15 && early.Client.Decor.PanesOf(early.Client.Map, 0).All(pane => pane.Gone), "the fire takes tires and windows");
        TestPlayer late = match.Join("B");
        match.Run(0.3);
        foreach (TestPlayer player in new[] { early, late })
        {
            ThingPiece there = player.Client.Things[2];
            Check.That(there.Damage == 1 && Math.Abs(there.BurnsFrom!.Value - car.BurnsFrom!.Value) < 0.02 && there.FlatTires == 15, "everybody sees the same fire");
        }

        Check.That(car.StageAt(car.BurnsFrom!.Value + ThingPiece.BurnSeconds) == VehicleStage.BurntOut, "it burns out");
        Check.That(!car.Harm(1, 99), "a wreck takes no more damage");
        match.Server.LargeThings.Reset();
        Check.That(Stage() == VehicleStage.Whole, "the next round has a new one");
    }

    [Test]
    public static void OnlyShotsThatHitAVehicleDamageIt()
    {
        using TestMatch match = Yard();
        TestPlayer player = DecorTests.Shooter(match, "base:pistol_standard", 0);
        ((IScriptWorld)match.Server).Players[0].Position = new Vector3(0, 0.01f, 0);
        player.Yaw = MathF.PI / 2;
        player.Pitch = 0.1f;
        match.Run(0.3);
        DecorTests.Fire(match, player);
        match.Run(0.4);
        Check.That(match.Server.LargeThings[2].Damage == 0, "over the roof");
        player.Pitch = -MathF.Atan2(player.Client.State.EyePosition.Y - 0.6f, 5.2f);
        match.Run(0.1);
        for (int i = 0; i < 4; i++)
        {
            DecorTests.Fire(match, player);
            match.Run(0.4);
        }

        float damage = match.Server.LargeThings[2].Damage;
        Check.That(damage is > 0.04f and < 0.3f && MathF.Abs(player.Client.Things[2].Damage - damage) < 0.06f, $"into the door: {damage}");
    }

    private static void Settle(TestMatch match) => match.RunUntil(() => match.Server.ThingsAreStill, 9, "everything lies still");

    /// <summary>The same things at the same place, and the same collision.</summary>
    private static void Agree(TestMatch match, TestPlayer player)
    {
        GameMap map = match.Server.CurrentMap;
        player.Client.FloatDecor();
        Check.That(player.Client.Map.Boxes.Count == map.Boxes.Count, $"as many boxes: {player.Client.Map.Boxes.Count} of {map.Boxes.Count}");
        for (int i = 0; i < map.Boxes.Count; i++)
        {
            Check.That(Vector3.Distance(map.Boxes[i].Bounds.Min, player.Client.Map.Boxes[i].Bounds.Min) < 0.01f && Vector3.Distance(map.Boxes[i].Bounds.Max, player.Client.Map.Boxes[i].Bounds.Max) < 0.01f, $"box {i} is the same");
        }

        for (int i = 0; i < match.Server.LargeThings.Count; i++)
        {
            ThingPiece here = player.Client.Things[i], there = match.Server.LargeThings[i];
            Check.That(Vector3.Distance(here.Pose.Center, there.Pose.Center) < 0.01f && here.Hits.Count == there.Hits.Count && here.FlatTires == there.FlatTires, $"thing {i} is the same");
        }
    }

    private static TestMatch Yard(GameSettings? settings = null)
    {
        const string map = """
            "boxes": [ { "center": [0, -0.5, 0], "size": [40, 1, 40], "material": "base:floor" }, { "center": [6, 0.6, 0], "size": [1.2, 1.2, 1.2], "material": "base:crate" },
                { "center": [6, 1.65, 0], "size": [0.9, 0.9, 0.9], "material": "base:crate" } ],
              "things": [ { "kind": "crate", "center": [6, 0.6, 0], "size": [1.2, 1.2, 1.2] }, { "kind": "crate", "center": [6, 1.65, 0], "size": [0.9, 0.9, 0.9] } ],
              "decor": [ { "type": "base:compact", "position": [-6, 0, 0], "yaw": 0 } ], "spawns": [ { "position": [0, 0, 12], "yaw": 0 }, { "position": [2, 0, 12], "yaw": 0 } ]
            """;
        using var mods = new TestMods();
        ModContent content = mods.Add("test", ("maps/yard.json", "{ \"id\": \"test:yard\", " + map + " }")).Load("test");
        return new TestMatch((settings ?? new GameSettings()) with { MapId = "test:yard", SpawnProtectionSeconds = 0 }, content);
    }
}
