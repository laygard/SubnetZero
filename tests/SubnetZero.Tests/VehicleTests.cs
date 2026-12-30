using System;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Tests;

/// <summary>Vehicles: solid decoration with windows that break, sheet metal that bullets get through, and an engine that stops them.</summary>
internal static class VehicleTests
{
    private const string Hall = """
        "boxes": [
          { "center": [0, -0.5, 0], "size": [40, 1, 40], "material": "base:floor" },
          { "center": [0, 1.5, -10], "size": [40, 3, 0.5], "material": "base:wall" }
        ],
        "spawns": [ { "position": [0, 0.01, 0], "yaw": 0 }, { "position": [15, 0.01, 15], "yaw": 0 }, { "position": [-15, 0.01, 15], "yaw": 0 } ]
        """;

    private static Weapon Rifle => TestMatch.BaseContent.Weapons.All.First(weapon => weapon.Id == "base:rifle_allround") with { DamageKeptPer25m = 1, DamageFalloff = null, Range = 100 };

    [Test]
    public static void BulletsPassSheetMetalWithLossButNotTheEngineAndTheWheels()
    {
        // The front looks to the left, so the side of the car is in front of the shooter.
        GameMap map = Content(90).Maps["test:hall"];
        PlayerPose[] behind = [.. new[] { -1.21f, 0.3f, -1.7f, 1.265f }.Select((x, i) => new PlayerPose((ushort)(i + 1), new Vector3(x, 0, -6), false))];
        TraceResult doors = Shoot(0.3f, 0.7f, Rifle);
        Check.That(doors.PlayerId == 2, "a bullet goes through both doors");
        float full = HitTest.Trace(map, new Vector3(0.3f, 0.7f, -5), -Vector3.UnitZ, Rifle, behind).Damage;
        Check.That(doors.Damage < full * 0.95f && doors.Damage > full * 0.5f, $"with some loss: {doors.Damage} of {full}");
        TraceResult windows = Shoot(0.3f, 1.1f, Rifle);
        Check.That(windows.PlayerId == 2, "and through the windows");
        Check.That(HitTest.Trace(map, new Vector3(0.3f, 1.1f, -5), -Vector3.UnitZ, Rifle, behind).Damage > windows.Damage, "glass costs a little, too");
        Weapon strongest = TestMatch.BaseContent.Weapons.All.MaxBy(weapon => weapon.PenetrationMeters)! with { Range = 100 };
        Check.That(Shoot(-1.4f, 0.5f, strongest).PlayerId == 0, "nothing gets through the engine");
        Check.That(Shoot(1.265f, 0.3f, strongest).PlayerId == 0, "nor through a wheel");
        Check.That(Shoot(0.3f, 0.1f, Rifle).PlayerId == 2, "below the car the way is free");
        Check.That(Shoot(0.3f, 0.7f, Rifle with { PenetrationMeters = 0 }).PlayerId == 0, "pellets without any force stay in the door");

        TraceResult Shoot(float x, float height, Weapon weapon) => HitTest.Trace(map, new Vector3(x, height, 0), -Vector3.UnitZ, weapon, behind);
    }

    [Test]
    public static void PlayersAreStoppedByVehiclesAndWindowsBreakForEverybody()
    {
        using var match = new TestMatch(new GameSettings { MapId = "test:hall", SpawnProtectionSeconds = 0 }, Content(90));
        TestPlayer player = match.Join("A");
        IScriptPlayer own = ((IScriptWorld)match.Server).Players[0];
        own.Position = new Vector3(0.75f, 0.01f, 0);
        Check.That(own.Give("base:pistol_revolver"), "a revolver");
        player.Slot = (byte)match.Server.Content.Weapons.All.First(entry => entry.Id == "base:pistol_revolver").Slot;
        match.Run(0.5);
        // The jump to this place was one, of course.
        float before = player.Client.LargestCorrection;
        player.Buttons = InputButtons.Forward;
        match.Run(2);
        player.Buttons = InputButtons.None;
        match.Run(0.5);
        float z = player.Client.State.Position.Z;
        Check.That(z is < -1.5f and > -2.0f, $"the car stops the player: {z}");
        Check.That(player.Client.LargestCorrection <= MathF.Max(before, 0.01f), "server and client agree");

        Check.That(((IScriptWorld)match.Server).Decor.Count == 0 && ((IScriptWorld)match.Server).DecorTypes.All(type => type.IsLoose), "scripts neither see the car nor its windows");
        Check.That(((IScriptWorld)match.Server).AddDecor("base:compact", Vector3.Zero, 0) is null, "nor can they add one");
        Vector3 way = new Vector3(player.Client.State.Position.X, 1.1f, -2.27f) - player.Client.State.EyePosition;
        player.Pitch = MathF.Atan2(way.Y, -way.Z);
        match.Run(0.3);
        player.Buttons = InputButtons.Fire;
        match.Run(0.05);
        player.Buttons = InputButtons.None;
        match.RunUntil(() => Broken(player) > 0, 2, "a window breaks");
        Check.That(Broken(player) <= 2, "only those on the way");
        TestPlayer guest = match.Join("B");
        match.RunUntil(() => Broken(guest) == Broken(player), 3, "who comes later sees the same");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));

        static int Broken(TestPlayer who) => Enumerable.Range(0, who.Client.Decor.Count).Count(i => who.Client.Decor[i].Gone);
    }

    [Test]
    public static void EveryVehicleHasFittingPartsAndStandsFree()
    {
        ModContent content = TestMatch.BaseContent;
        string[] kinds = [.. content.Decor.Where(type => type.IsSolid).Select(type => type.Id)];
        string[] withWindows = ["base:compact", "base:van", "base:pickup", "base:truck"];
        Check.That(withWindows.All(id => content.Decor.First(type => type.Id == id).Panes!.Any(pane => pane.Id == "windscreen")), "cars have windows");
        foreach (DecorInfo type in content.Decor.Where(type => type.IsSolid))
        {
            Check.That(type.FindProblem() is null && type.Solids!.Any(part => part.Kind == "block"), $"{type.Id}: something that stops bullets");
            Check.That(content.HasText("de", type.NameKey) && content.HasText("en", type.NameKey), $"{type.Id}: a name");
        }

        GameMap[] maps = [.. content.Maps.Values.Where(map => map.Fixtures.Count > 0)];
        Check.That(maps.Length >= 2 && kinds.All(id => maps.Any(map => map.Fixtures.Any(fixture => fixture.Type.Id == id))), "all of them stand somewhere");
        foreach (GameMap map in maps)
        {
            MapBox[] walls = [.. map.Boxes.Where(box => box.Build == BoxBuild.Wall)], parts = [.. map.Boxes.Where(box => box.Build != BoxBuild.Wall)];
            foreach (MapBox part in parts)
            {
                var inner = new Aabb(part.Bounds.Min + new Vector3(0.005f), part.Bounds.Max - new Vector3(0.005f));
                Check.That(!walls.Any(wall => wall.Bounds.Overlaps(inner)), $"{map.Id}: a vehicle at {part.Bounds.Min} is inside of a wall");
                Check.That(!map.Spawns.Any(spawn => PlayerState.BoundsAt(spawn.Position, PlayerState.StandingHeight).Overlaps(part.Bounds)), $"{map.Id}: a vehicle at {part.Bounds.Min} is on a starting point");
            }

            // Nobody has to squeeze past: beside every place that is close to a vehicle there is another one farther away.
            var before = new NavGrid(map);
            Check.That(map.Fixtures.All(fixture => before.Places.Any(place => Vector3.Distance(place, fixture.Position) < 3.5f)), $"{map.Id}: people get to the vehicles");
        }
    }

    [Test]
    public static void VehiclesOfTheSceneryStandWhereNobodyGetsTo()
    {
        GameMap[] maps = [.. TestMatch.BaseContent.Maps.Values.Where(map => map.Scenery.Count > 0)];
        Check.That(maps.Length > 0, "some maps have vehicles beyond the border");
        foreach (GameMap map in maps)
        {
            Check.That(map.Scenery.FirstOrDefault(thing => !map.IsOutside(thing.Position)) is not MapDecor wrong, $"{map.Id}: a vehicle without collision within the border");
            Check.That(map.Original.WithStages([.. Enumerable.Repeat((byte)1, map.Breaches.Count)]).Scenery.Count == map.Scenery.Count, $"{map.Id}: they stay when walls break");
        }
    }

    [Test]
    public static void MistakesInVehiclesAreExplained()
    {
        Expect(() => Content(45), "multiple of 90");
        var type = TestMatch.BaseContent.Decor.First(entry => entry.Id == "base:compact");
        Check.That(type.FindProblem() is null, "the car itself is right");
        Check.That((type with { Solids = [] }).FindProblem()?.Contains("'panes' only work", StringComparison.Ordinal) == true, "windows without a car");
        Check.That((type with { Solids = [type.Solids![0] with { Kind = "wood" }] }).FindProblem()?.Contains("'solids' needs", StringComparison.Ordinal) == true, "an unknown kind");
        Check.That((type with { Paint = "blue" }).FindProblem()?.Contains("'paint' needs", StringComparison.Ordinal) == true, "a word instead of a color");
        Expect(() => Content(90, "base:compact", "red"), "needs a color");
        Expect(() => Content(90, "base:wreck", "#8c3327"), "only works for kinds");
        Check.That(Content(90, "base:compact", "#8c3327").Maps["test:hall"].Fixtures[0].Paint == "#8c3327", "another color");
        Check.That((type with { Explosive = new BlastInfo { Radius = 3, Damage = 3 } }).FindProblem()?.Contains("never breaks", StringComparison.Ordinal) == true, "an explosive car");

        static void Expect(Action action, string text)
        {
            try
            {
                action();
            }
            catch (ModException problem)
            {
                Check.That(problem.Message.Contains(text, StringComparison.Ordinal), problem.Message);
                return;
            }

            Check.That(false, $"no problem found: {text}");
        }
    }

    private static ModContent Content(int yaw, string type = "base:compact", string? paint = null)
    {
        using var mods = new TestMods();
        return mods.Add("test", ("maps/hall.json", $$"""{ "id": "test:hall", {{Hall}}, "decor": [{ "type": "{{type}}", "position": [0, 0, -3], "yaw": {{yaw}}{{(paint is null ? "" : $", \"paint\": \"{paint}\"")}} }] }""")).Load("test");
    }
}
