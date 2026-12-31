using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Tests;

/// <summary>Falling bodies and the ground below them. Both are only shown, but wrong places would look strange.</summary>
internal static class BodyTests
{
    private static GameMap Room(string extraBoxes = "") => GameMap.Parse("room", $$"""
        { "boxes": [ { "center": [0, -0.5, 0], "size": [100, 1, 100], "material": "floor" } {{extraBoxes}} ],
          "spawns": [ { "position": [0, 0, 0], "yaw": 0 } ] }
        """);

    private static Vector3 HeadOf(FallPlan plan)
    {
        var ahead = new Vector3(-MathF.Sin(plan.Yaw), 0, -MathF.Cos(plan.Yaw));
        return plan.Rest + (ahead * (plan.Style == FallStyle.Forward ? 1 : -1) * FallPlan.ReachOf(plan.Style).Head);
    }

    [Test]
    public static void BodiesFallWhereTheBulletGoes()
    {
        GameMap map = Room();
        // The player looks towards -Z.
        FallPlan front = FallPlan.Create(map, Vector3.Zero, 0, new Vector3(0, 0, 1), 0.2f, 1, false)!.Value;
        Check.That(front.Style == FallStyle.Backward && HeadOf(front).Z > 1, $"hit from the front: {front}");
        FallPlan back = FallPlan.Create(map, Vector3.Zero, 0, new Vector3(0, 0, -1), 0.2f, 1, false)!.Value;
        Check.That(back.Style == FallStyle.Forward && HeadOf(back).Z < -1, $"hit from behind: {back}");
        FallPlan hard = FallPlan.Create(map, Vector3.Zero, 0, new Vector3(0, 0, 1), 1, 1, false)!.Value;
        Check.That(hard.Style == FallStyle.Thrown && hard.Rest.Z > 0.5f, $"a hard hit throws: {hard}");
        FallPlan side = FallPlan.Create(map, Vector3.Zero, 0, new Vector3(1, 0, 0), 0.2f, 1, false)!.Value;
        Check.That(HeadOf(side).X > 1, $"hit from the side: {side}");
        FallPlan funny = FallPlan.Create(map, Vector3.Zero, 0, new Vector3(1, 0, 0), 0.2f, 1, true)!.Value;
        Check.That(funny.Style == FallStyle.Funny && funny.Hop > 0.3f, $"not serious: {funny}");
        Check.That(front == FallPlan.Create(map, Vector3.Zero, 0, new Vector3(0, 0, 1), 0.2f, 1, false), "the same on every computer");
    }

    [Test]
    public static void BodiesStayOutOfWallsAndOffEdges()
    {
        // A wall half a meter behind the player, who is shot from the front.
        GameMap wall = Room(""", { "center": [0, 1.5, 0.9], "size": [20, 3, 0.8], "material": "wall" }""");
        for (uint seed = 0; seed < 20; seed++)
        {
            Vector3 head = HeadOf(FallPlan.Create(wall, Vector3.Zero, 0, new Vector3(0, 0, 1), seed / 20f, seed, seed % 3 == 0)!.Value);
            Check.That(head.Z < 0.55f, $"head at {head}");
        }

        // A narrow roof, 5 m high, along the X axis.
        GameMap roof = Room(""", { "center": [0, 2.5, 0], "size": [20, 5, 1], "material": "wall" }""");
        FallPlan above = FallPlan.Create(roof, new Vector3(0, 5, 0), 0, new Vector3(0, 0, 1), 0.2f, 3, false)!.Value;
        Check.That(MathF.Abs(HeadOf(above).Z) < 0.5f && MathF.Abs(above.Rest.Y - 5) < 0.01f, $"lies along the roof: {above}");

        FallPlan air = FallPlan.Create(Room(), new Vector3(0, 3, 0), 0, Vector3.Zero, 0, 3, false)!.Value;
        Check.That(air.Rest.Y == 0, "comes down to the ground");
        Check.That(FallPlan.Create(Room(), new Vector3(200, 0, 0), 0, Vector3.Zero, 0, 3, false) is null, "nothing lies where there is no ground");
    }

    [Test]
    public static void BodiesFollowStairs()
    {
        // Steps of 20 cm up along +X, too narrow to lie across.
        string steps = string.Concat(Enumerable.Range(1, 12).Select(i =>
            FormattableString.Invariant($", {{ \"center\": [{i * 0.35f}, {i * 0.1f}, 0], \"size\": [0.35, {i * 0.2f}, 1.2], \"material\": \"floor\" }}")));
        GameMap map = Room($$"""{{steps}}, { "center": [2, 2, 1.1], "size": [6, 6, 1], "material": "wall" }, { "center": [2, 2, -1.1], "size": [6, 6, 1], "material": "wall" }""");
        FallPlan plan = FallPlan.Create(map, new Vector3(2.1f, 1.2f, 0), MathF.PI / 2, new Vector3(1, 0, 0), 0.1f, 1, false)!.Value;
        Check.That(MathF.Abs(plan.Tilt) is > 0.3f and < 0.8f, $"{plan}");
        Check.That(MathF.Sign(plan.Tilt) == MathF.Sign(HeadOf(plan).X - plan.Rest.X), "the head is higher if it lies upwards");
    }

    [Test]
    public static void BodiesFindRoomOnEveryMap()
    {
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values)
        {
            int bad = 0;
            foreach (SpawnPoint spawn in map.Spawns)
            {
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * MathF.Tau / 8;
                    var push = new Vector3(MathF.Sin(angle), 0, MathF.Cos(angle));
                    FallPlan? plan = FallPlan.Create(map, spawn.Position, spawn.Yaw, push, i / 8f, (uint)i, i == 7);
                    Check.That(plan is not null, $"{map.Id}: no ground at {spawn.Position}");
                    // The middle of the head has to be free, a little below the usual height for lying.
                    Vector3 head = HeadOf(plan!.Value) + new Vector3(0, 0.3f + (MathF.Tan(plan.Value.Tilt) * 1.5f), 0);
                    bad += map.IsFree(new Aabb(head - new Vector3(0.05f), head + new Vector3(0.05f))) ? 0 : 1;
                }
            }

            Check.That(bad * 50 <= map.Spawns.Count * 8, $"{map.Id}: {bad} of {map.Spawns.Count * 8} heads are inside of something");
        }
    }

    [Test]
    public static void ChancesOfADeathAreEvenlySpread()
    {
        int funny = 0;
        for (int i = 0; i < 4000; i++)
        {
            uint seed = FallPlan.SeedOf((ushort)(i % 32), new Vector3(i * 0.37f % 40, 0, i * 0.73f % 40));
            funny += FallPlan.Roll(seed, 10) < 15 ? 1 : 0;
        }

        Check.That(funny is > 480 and < 720, $"{funny} of 4000 with a chance of 15 %");
    }

    [Test]
    public static void SurfacesAreFoundInTheModelOfAMap()
    {
        var surfaces = new SurfaceMap(new Aabb(new Vector3(-10), new Vector3(10)));
        Quad(new Vector3(-5, 0, -5), new Vector3(5, 0, 5), SurfaceKind.Sand);
        Quad(new Vector3(-1, 0.05f, -1), new Vector3(1, 0.05f, 1), SurfaceKind.Wood);
        Quad(new Vector3(3, 0.6f, 3), new Vector3(5, 0.6f, 5), SurfaceKind.Water);
        Check.That(surfaces.At(new Vector3(3, 0.01f, 0), Vector3.UnitY) == SurfaceKind.Sand, "sand");
        Check.That(surfaces.At(new Vector3(0.2f, 0.05f, 0.3f), Vector3.UnitY) == SurfaceKind.Wood, "the plank lies on the sand");
        Check.That(surfaces.At(new Vector3(3, 0.01f, 0), Vector3.UnitX) is null, "faces another way");
        Check.That(surfaces.At(new Vector3(8, 0, 8), Vector3.UnitY) is null, "nothing there");
        Check.That(surfaces.WaterAbove(new Vector3(4, 0, 4), 2) is 0.6f && surfaces.WaterAbove(new Vector3(0, 0, 0), 2) is null, "wet and dry");
        Vector3? splash = surfaces.WaterHit(new Vector3(4, 1.6f, 3.5f), new Vector3(4, -0.4f, 4.5f));
        Check.That(splash is Vector3 place && Vector3.Distance(place, new Vector3(4, 0.6f, 4)) < 0.01f, $"splash at {splash}");
        Check.That(surfaces.WaterHit(new Vector3(0, 1.6f, 0), new Vector3(0, -0.4f, 1)) is null, "no water there");

        void Quad(Vector3 min, Vector3 max, SurfaceKind kind)
        {
            surfaces.Add(min, new Vector3(max.X, min.Y, min.Z), max, kind);
            surfaces.Add(min, max, new Vector3(min.X, min.Y, max.Z), kind);
        }
    }

    [Test]
    public static void MarksRestOnWhatIsDrawn()
    {
        var surfaces = new SurfaceMap(new Aabb(new Vector3(-10), new Vector3(10)));
        // A fold of sheet metal 4 cm behind the box of the collision, and boards beside it that stand
        Wall(0, 1, -0.04f, SurfaceKind.Metal, 1);
        Wall(2, 3, 0, SurfaceKind.Wood, 0.5f);
        Wall(4, 5, 0, SurfaceKind.Wood, 1);
        Check.That(surfaces.Rest(new Vector3(0.5f, 1, 0), Vector3.UnitZ, 0.06f, 0.12f) is var (deep, side, _, _) && Vector3.Distance(deep, new Vector3(0.5f, 1, -0.04f)) < 0.001f && side.Z > 0.99f, "in the fold");
        Check.That(surfaces.Rest(new Vector3(0.5f, 1, 0), Vector3.UnitZ, 0.012f, 0.012f) is null, "too deep");
        Check.That(surfaces.Rest(new Vector3(1.1f, 1, 0), Vector3.UnitZ, 0.06f, 0.12f) is null, "beside the edge");
        Check.That(surfaces.Rest(new Vector3(2.5f, 1, 0), Vector3.UnitZ, 0.06f, 0.12f) is var (_, _, up, _) && MathF.Abs(up.Y) > 0.99f, "boards that stand");
        Check.That(surfaces.Rest(new Vector3(4.5f, 1, 0), Vector3.UnitZ, 0.06f, 0.12f) is var (_, _, lying, _) && MathF.Abs(lying.X) > 0.99f, "boards that lie");

        // A door 10 cm in front of its wall, and a cable
        Wall(6, 9, 0, SurfaceKind.Concrete, 1);
        Wall(6, 7, 0.1f, SurfaceKind.Wood, 0.5f);
        Wall(8, 8.02f, 0.1f, SurfaceKind.Metal, 1);
        Check.That(surfaces.Front(new Vector3(6.5f, 1, 0), Vector3.UnitZ, 0.24f) is var (door, _, _, kind) && MathF.Abs(door.Z - 0.1f) < 0.001f && kind == SurfaceKind.Wood, "the door");
        Vector3 aslant = Vector3.Normalize(new Vector3(-1, 0, 1));
        Check.That(surfaces.Front(new Vector3(6.5f, 1, 0), aslant, 0.34f) is var (aside, _, _, _) && Vector3.Distance(aside, new Vector3(6.4f, 1, 0.1f)) < 0.001f, "the door from the side");
        Check.That(surfaces.Front(new Vector3(8.01f, 1, 0), Vector3.UnitZ, 0.24f) is null, "a cable");

        void Wall(float left, float right, float z, SurfaceKind kind, float grain)
        {
            surfaces.Add(new Vector3(left, 0, z), new Vector3(right, 0, z), new Vector3(right, 2, z), kind, null, grain);
            surfaces.Add(new Vector3(left, 0, z), new Vector3(right, 2, z), new Vector3(left, 2, z), kind, null, grain);
        }
    }

    [Test]
    public static void TheGroundOfTheMapsIsKnown()
    {
        foreach ((string id, SurfaceKind[] expected) in new[]
        {
            ("base:karawanserei", new[] { SurfaceKind.Sand, SurfaceKind.Concrete }),
            ("base:wadi", [SurfaceKind.Sand, SurfaceKind.Concrete]),
            ("base:pegelturm", [SurfaceKind.Concrete, SurfaceKind.Tiles, SurfaceKind.Metal]),
            ("base:uboot", [SurfaceKind.Tiles, SurfaceKind.Metal]),
            ("base:borgo", [SurfaceKind.Wood, SurfaceKind.Concrete]),
            ("base:freight_yard", [SurfaceKind.Concrete]),
            ("base:skigebiet", [SurfaceKind.Wood, SurfaceKind.Tiles, SurfaceKind.Water]),
            ("base:flugzeughalle", [SurfaceKind.Metal, SurfaceKind.Concrete]),
            ("base:freibad", [SurfaceKind.Grass, SurfaceKind.Tiles, SurfaceKind.Concrete, SurfaceKind.Water]),
            ("base:fischerdorf", [SurfaceKind.Wood, SurfaceKind.Concrete]),
            ("base:power_plant", [SurfaceKind.Concrete]),
            ("base:switch", [SurfaceKind.Plastic, SurfaceKind.Concrete, SurfaceKind.Metal]),
        })
        {
            GameMap map = TestMatch.BaseContent.Maps[id];
            SurfaceMap surfaces = Read(map);
            IReadOnlyList<Vector3> places = new NavGrid(map).Places.ToList();
            var found = new Dictionary<SurfaceKind, int>();
            int unknown = 0;
            foreach (Vector3 place in places)
            {
                SurfaceKind? kind = surfaces.WaterAbove(place, 1.5f) is null ? surfaces.At(place, Vector3.UnitY) : SurfaceKind.Water;
                unknown += kind is null ? 1 : 0;
                found[kind ?? SurfaceKind.Concrete] = found.GetValueOrDefault(kind ?? SurfaceKind.Concrete) + 1;
            }

            string summary = $"{id}: {string.Join(", ", found.Select(pair => $"{pair.Key} {pair.Value * 100 / places.Count} %"))}, unknown {unknown * 100 / places.Count} %, {surfaces.Count} triangles";
            Check.That(unknown * 10 < places.Count, summary);
            Check.That(expected.All(kind => found.GetValueOrDefault(kind) * 100 >= places.Count), summary);
        }
    }

    [Test]
    public static void StepsTellTheGroundsApart()
    {
        foreach ((string id, StepKind[] expected) in new[]
        {
            ("base:karawanserei", new[] { StepKind.Sand, StepKind.Stone }),
            ("base:wadi", [StepKind.Sand, StepKind.Stone]),
            ("base:freibad", [StepKind.Grass, StepKind.Tiles, StepKind.Stone]),
            ("base:fischerdorf", [StepKind.Wood, StepKind.Stone]),
            ("base:power_plant", [StepKind.Concrete, StepKind.Asphalt]),
            ("base:switch", [StepKind.Plastic]),
            ("base:skigebiet", [StepKind.Snow, StepKind.Wood, StepKind.Tiles]),
            ("base:flugzeughalle", [StepKind.Metal, StepKind.Concrete]),
        })
        {
            GameMap map = TestMatch.BaseContent.Maps[id];
            SurfaceMap surfaces = Read(map);
            IReadOnlyList<Vector3> places = new NavGrid(map).Places.ToList();
            var found = places.GroupBy(place => surfaces.StepsAt(place) ?? StepKind.Concrete).ToDictionary(group => group.Key, group => group.Count() * 100f / places.Count);
            string summary = $"{id}: {string.Join(", ", found.Select(pair => $"{pair.Key} {pair.Value:0.0} %"))}";
            Console.WriteLine(summary);
            Check.That(expected.All(kind => found.GetValueOrDefault(kind) >= 1), summary);
        }
    }

    [Test]
    public static void AJumpEndsWithOneLandingAtEveryFrameRate()
    {
        foreach (int rate in (int[])[30, 60, 144, 300])
        {
            // Runs 1 s, jumps while running, runs on.
            var counter = new StepCounter();
            const float jump = 2 * 5.6f / 15;
            (int before, int inAir, int after, int landings, float fall) = (0, 0, 0, 0, 0);
            Vector3 last = Place(0);
            for (int i = 1; i <= rate * 3; i++)
            {
                float time = i / (float)rate;
                Vector3 now = Place(time);
                (bool step, float height) = counter.Move(last, now, false, 1f / rate, now.Y > 0.12f ? Footing.Air : Footing.Ground);
                bool air = time is > 1.12f and < 1 + jump - 0.05f;
                (before, inAir, after) = (before + (step && time < 1 ? 1 : 0), inAir + (step && air ? 1 : 0), after + (step && time > 1 + jump ? 1 : 0));
                (landings, fall) = height > 0 ? (landings + 1, height) : (landings, fall);
                last = now;
            }

            Check.That(before >= 2 && inAir == 0 && after >= 2, $"{rate} Hz: {before} steps, {inAir} in the air, {after}");
            Check.That(landings == 1 && fall is > 0.8f and < 1.1f, $"{rate} Hz: {landings} landings from {fall} m");

            static Vector3 Place(float time)
            {
                float air = Math.Clamp(time - 1, 0, jump);
                return new Vector3(time * 5, (5.6f * air) - (7.5f * air * air), 0);
            }
        }
    }

    [Test]
    public static void OnlyQuickStepsAreHeardExceptInDeepWater()
    {
        Check.That(Walk(5, false, Footing.Ground) >= 4, "running");
        Check.That(Walk(2.4f, false, Footing.Ground) == 0, "walking is silent");
        Check.That(Walk(5, true, Footing.Ground) == 0, "crouching is silent");
        Check.That(Walk(2.4f, false, Footing.Deep) >= 2, "wading is heard");
        // Into deep water from above: one splash, and none when the feet touch the ground later.
        var diver = new StepCounter();
        Check.That(diver.Move(new Vector3(0, 3, 0), new Vector3(0, 1.5f, 0), false, 0.3f, Footing.Air).Fall == 0, "still falling");
        Check.That(diver.Move(new Vector3(0, 1.5f, 0), Vector3.Zero, false, 0.3f, Footing.Swims).Fall >= 1.5f, "splash");
        Check.That(diver.Move(Vector3.Zero, new Vector3(0.1f, -1, 0), false, 0.3f, Footing.Swims) == (false, 0), "swimming is no walking");
        Check.That(diver.Move(new Vector3(0.1f, -1, 0), new Vector3(0.1f, -1, 0), false, 0.3f, Footing.Deep).Fall == 0, "gets out of the water");
        // Down a stair: short moments without ground, no landing.
        var counter = new StepCounter();
        Vector3 last = Vector3.Zero;
        for (int i = 1; i < 120; i++)
        {
            var now = new Vector3(i * 0.08f, -0.2f * (i / 4), 0);
            Check.That(counter.Move(last, now, false, 1 / 60f, i % 4 == 0 ? Footing.Air : Footing.Ground).Fall == 0, "a stair is no fall");
            last = now;
        }

        static int Walk(float speed, bool crouching, Footing footing)
        {
            var counter = new StepCounter();
            return Enumerable.Range(0, 120).Count(i => counter.Move(new Vector3(i * speed / 60, 0, 0), new Vector3((i + 1) * speed / 60, 0, 0), crouching, 1 / 60f, footing).Step);
        }
    }

    [Test]
    public static void WallsOfTheMapsAreKnown()
    {
        foreach (string id in (string[])["base:karawanserei", "base:freibad", "base:fischerdorf", "base:power_plant", "base:switch", "base:wadi", "base:pegelturm", "base:borgo", "base:freight_yard", "base:skigebiet", "base:flugzeughalle", "base:uboot"])
        {
            GameMap map = TestMatch.BaseContent.Maps[id];
            SurfaceMap surfaces = Read(map);
            Aabb area = SurfaceMap.AreaOf(map);
            var random = new Random(5);
            int hits = 0;
            int unknown = 0;
            foreach (SpawnPoint spawn in map.Spawns)
            {
                for (int i = 0; i < 60; i++)
                {
                    float angle = random.NextSingle() * MathF.Tau;
                    var way = Vector3.Normalize(new Vector3(MathF.Sin(angle), (random.NextSingle() * 0.5f) - 0.25f, MathF.Cos(angle)));
                    Vector3 eye = spawn.Position + new Vector3(0, 1.6f, 0);
                    if (map.FirstHit(eye, way, 60) is not (float distance, Vector3 normal))
                    {
                        continue;
                    }

                    Vector3 point = eye + (way * distance);
                    // The invisible border of the map has no surface, and nothing may appear there. Broken walls and gates close to it are part of it.
                    bool border = MathF.Min(point.X - area.Min.X, area.Max.X - point.X) < 2 || MathF.Min(point.Z - area.Min.Z, area.Max.Z - point.Z) < 2;
                    if (!border)
                    {
                        hits++;
                        unknown += surfaces.At(point, normal) is null ? 1 : 0;
                    }
                }
            }

            Check.That(unknown * 12 < hits, $"{id}: {unknown} of {hits} hits have no known surface");
        }
    }

    [Test]
    public static void WrongSurfacesAreExplained()
    {
        using var mods = new TestMods();
        mods.Add("wrong", ("materials/x.json", """{ "id": "wrong:x", "surface": "cheese" }"""));
        string message = "";
        try
        {
            mods.Load("wrong");
        }
        catch (ModException exception)
        {
            message = exception.Message;
        }

        Check.That(message.Contains("'cheese'") && message.Contains("wood"), message);
    }

    [Test]
    public static void EveryGroundHasItsSounds()
    {
        foreach (SurfaceKind kind in Enum.GetValues<SurfaceKind>())
        {
            string name = kind.ToString().ToLowerInvariant();
            if (kind != SurfaceKind.Concrete)
            {
                Check.That(Exists($"impact_{name}_1.ogg") && Exists($"impact_{name}_3.ogg"), $"bullets on {name}");
            }

        }

        foreach (string name in Enum.GetNames<StepKind>().Select(name => name.ToLowerInvariant()))
        {
            Check.That(Enumerable.Range(1, 6).All(take => Exists($"step_{name}_{take}.ogg")), $"steps on {name}");
            Check.That(Enumerable.Range(1, 3).All(take => Exists($"land_{name}_{take}.ogg")), $"landing on {name}");
        }

        static bool Exists(string file) => File.Exists(Path.Combine(TestMatch.ModsFolder, "base", "assets", "sounds", file));
    }

    private static SurfaceMap Read(GameMap map)
    {
        byte[] data = File.ReadAllBytes(TestMatch.BaseContent.Locate(map.Model!));
        int length = BitConverter.ToInt32(data, 12);
        using JsonDocument document = JsonDocument.Parse(data.AsMemory(20, length));
        JsonElement root = document.RootElement;
        List<string> materials = root.GetProperty("materials").EnumerateArray().Select(material => material.GetProperty("name").GetString()!).ToList();
        var result = new SurfaceMap(SurfaceMap.AreaOf(map));
        foreach (JsonElement part in root.GetProperty("meshes").EnumerateArray().SelectMany(mesh => mesh.GetProperty("primitives").EnumerateArray()))
        {
            string material = materials[part.GetProperty("material").GetInt32()];
            if (TestMatch.BaseContent.SurfaceOf(material) is not SurfaceKind kind)
            {
                continue;
            }

            ReadOnlySpan<Vector3> points = MemoryMarshal.Cast<byte, Vector3>(Bytes(part.GetProperty("attributes").GetProperty("POSITION").GetInt32(), out _));
            ReadOnlySpan<byte> raw = Bytes(part.GetProperty("indices").GetInt32(), out int type);
            int count = raw.Length / (type == 5125 ? 4 : 2);
            for (int i = 0; i + 2 < count; i += 3)
            {
                result.Add(points[Index(raw, type, i)], points[Index(raw, type, i + 1)], points[Index(raw, type, i + 2)], kind, TestMatch.BaseContent.StepsOf(material));
            }
        }

        return result;

        ReadOnlySpan<byte> Bytes(int number, out int type)
        {
            JsonElement accessor = root.GetProperty("accessors")[number];
            JsonElement view = root.GetProperty("bufferViews")[accessor.GetProperty("bufferView").GetInt32()];
            type = accessor.GetProperty("componentType").GetInt32();
            int size = accessor.GetProperty("type").GetString() == "VEC3" ? 12 : type == 5125 ? 4 : 2;
            return data.AsSpan(28 + length + view.GetProperty("byteOffset").GetInt32(), accessor.GetProperty("count").GetInt32() * size);
        }

        static int Index(ReadOnlySpan<byte> raw, int type, int i) => type == 5125 ? BitConverter.ToInt32(raw[(i * 4)..]) : BitConverter.ToUInt16(raw[(i * 2)..]);
    }
}
