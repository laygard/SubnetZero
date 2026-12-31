using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Loose decoration: breaking, coming back, scripts, and where it stands on the maps.</summary>
internal static class DecorTests
{
    private const string Hall = """
        "boxes": [
          { "center": [0, -0.5, 0], "size": [40, 1, 40], "material": "base:floor" },
          { "center": [0, 1.5, -10], "size": [40, 3, 0.5], "material": "base:wall" }
        ],
        "spawns": [ { "position": [0, 0.01, 0], "yaw": 0 }, { "position": [15, 0.01, 15], "yaw": 0 }, { "position": [-15, 0.01, 15], "yaw": 0 } ]
        """;

    [Test]
    public static void TargetsOfTheRangeShowTheDamageAndComeBack()
    {
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = "base:range", MapId = "base:range" });
        TestPlayer player = match.Join("A");
        match.Run(0.5);
        // From the back of the hall to the counter, where no wall hides the targets.
        player.Buttons = InputButtons.Forward;
        match.Run(3);
        player.Buttons = InputButtons.None;
        match.Run(0.5);
        MapDecor target = TestMatch.BaseContent.Maps["base:range"].Decor.Where(thing => thing.Type == "base:target_person")
            .MinBy(thing => Vector3.Distance(thing.Position, player.Client.State.Position))!;
        Vector3 way = target.Position + new Vector3(0, 1.2f, 0) - player.Client.State.EyePosition;
        player.Yaw = MathF.Atan2(-way.X, -way.Z);
        player.Pitch = MathF.Asin(way.Y / way.Length());
        List<string> lines = [];
        // The first shot may miss, every weapon has a little spread.
        for (int i = 0; i < 6 && !lines.Any(line => line.Contains("range.hit|", StringComparison.Ordinal)); i++)
        {
            Fire(match, player);
            match.Run(0.7);
            while (player.Client.TryGetMessage(out ServerMessage? message))
            {
                lines.Add($"{message}");
            }
        }

        Check.That(lines.Any(line => line.Contains("range.hit|", StringComparison.Ordinal) && line.Contains("weapon.", StringComparison.Ordinal)), $"{player.Client.State.Position} at {target.Position}: {string.Join(", ", lines)}");
        match.Run(2.5);
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
        Check.That(Enumerable.Range(0, player.Client.Decor.Count).All(i => !player.Client.Decor[i].Gone), "all targets stand again");
    }

    [Test]
    public static void ShotsBreakThingsButAreNotStoppedByThem()
    {
        var things = new[] { Thing("base:carton", 0, 0, -3), Thing("base:target_person", 0, 0, -5), Thing("base:target_person", 0, 0, -12), Thing("base:target_person", 3, 0, -3) };
        using TestMatch match = Start(things);
        TestPlayer shooter = Shooter(match, "base:pistol_revolver", pitch: -0.458f);
        Fire(match, shooter);
        match.RunUntil(() => shooter.Client.Decor[0].Gone, 2, "the box in front breaks, and the shooter gets to know it");
        Check.That(!Gone(match, 1) && !Gone(match, 2) && !Gone(match, 3), "the bullet went into the ground behind it");
        shooter.Pitch = 0;
        for (int i = 0; i < 6 && !Gone(match, 1); i++)
        {
            match.Run(0.7);
            Fire(match, shooter);
        }

        Check.That(Gone(match, 1) && !Gone(match, 2) && !Gone(match, 3), "nothing behind the wall and nothing beside the way");
    }

    [Test]
    public static void EveryPelletCounts()
    {
        using TestMatch match = Start([Thing("base:crate", 0, 0, -3)]);
        TestPlayer shooter = Shooter(match, "base:shotgun_pump", pitch: -0.35f);
        Weapon weapon = TestMatch.BaseContent.Weapons.All.First(entry => entry.Id == "base:shotgun_pump");
        Check.That(weapon.Damage < 90 && weapon.Damage * weapon.Pellets > 90, "one pellet is not enough for a crate, all together are");
        Fire(match, shooter);
        match.RunUntil(() => shooter.Client.Decor[0].Gone, 2, "one shot breaks the crate");
    }

    [Test]
    public static void MeleeAndBoltsBreakThings()
    {
        using TestMatch match = Start([Thing("base:mug", 0, 1.6f, -1), Thing("base:monitor", 0, 1.4f, -6)]);
        TestPlayer player = Shooter(match, "base:knife", pitch: 0);
        Fire(match, player);
        match.RunUntil(() => player.Client.Decor[0].Gone, 2, "the knife breaks the mug");
        Check.That(!Gone(match, 1), "too far away for a knife");
        player = Shooter(match, "base:crossbow", pitch: 0);
        Fire(match, player);
        match.RunUntil(() => player.Client.Decor[1].Gone, 3, "the bolt breaks the monitor in flight");
    }

    [Test]
    public static void WhatStandsOnSomethingBreaksWithIt()
    {
        using TestMatch match = Start([Thing("base:desk", 0, 0, -4, 90), Thing("base:monitor", 0, 0.74f, -4), Thing("base:mug", 0.2f, 0.74f, -4.4f), Thing("base:mug", 0.5f, 0.74f, -4)]);
        var world = (IScriptWorld)match.Server;
        Check.That(world.Decor[0].Loaded && !world.Decor[1].Loaded, "the desk carries something");
        Check.That(world.BreakDecor(0, Vector3.UnitY, null), "it breaks");
        Check.That(Gone(match, 0) && Gone(match, 1) && Gone(match, 2) && !Gone(match, 3), "with everything on it. The desk is turned, so the last mug stands beside it");
        Check.That(!world.BreakDecor(0, Vector3.UnitY, null), "nothing breaks twice");
    }

    [Test]
    public static void ExplosionsBreakWhatTheyReachAndSetOffGasBottles()
    {
        var things = new[] { Thing("base:carton", 0, 0, -5), Thing("base:gas_bottle", 2, 0, -5), Thing("base:gas_bottle", 3.2f, 0, -5), Thing("base:carton", 4.4f, 0, -5), Thing("base:carton", 1, 0, -11.5f), Thing("base:carton", -9, 0, -5) };
        using TestMatch match = Start(things);
        TestPlayer player = Shooter(match, "base:knife", pitch: 0);
        var world = (IScriptWorld)match.Server;
        IScriptPlayer victim = world.Players.Single();
        victim.Position = new Vector3(3.2f, 0.01f, -3);
        world.Explode(new Vector3(0, 0.2f, -4), 3.2f, 200, null);
        Check.That(Gone(match, 0) && Gone(match, 1) && !Gone(match, 2) && victim.Health == 100, "the first bottle has not exploded yet");
        match.Run(0.6);
        Check.That(Gone(match, 2) && Gone(match, 3), "one bottle sets off the other, which reaches the box behind it");
        Check.That(!Gone(match, 4) && !Gone(match, 5), "not through the wall and not everywhere");
        Check.That(victim.Alive && victim.Health is < 100 and >= 40, $"bottles hurt, but do not kill: {victim.Health}");
        match.RunUntil(() => Enumerable.Range(0, 6).All(i => player.Client.Decor[i].Gone == Gone(match, i)), 2, "the player sees the same");
    }

    [Test]
    public static void EverythingComesBackInTheNextRound()
    {
        using TestMatch match = Start([Thing("base:crate", 0, 0, -3), Thing("base:mug", 0, 0.9f, -3), Thing("base:chair", 4, 0, -3)]);
        TestPlayer player = match.Join("A");
        var world = (IScriptWorld)match.Server;
        world.BreakDecor(0, Vector3.UnitY, null);
        world.RemoveDecor(2);
        world.AddDecor("base:barrel", new Vector3(0, 0, 5), 0);
        match.RunUntil(() => player.Client.Decor.Count == 4 && player.Client.Decor[2].Gone, 2, "the client follows");
        world.ClearField();
        Check.That(world.Decor.Count == 3 && world.Decor.All(piece => !piece.Broken), "a new round");
        match.RunUntil(() => player.Client.Decor.Count == 3 && Enumerable.Range(0, 3).All(i => !player.Client.Decor[i].Gone), 2, "also for the client");
        world.BreakDecor(1, Vector3.UnitY, null);
        world.RemoveDecor(2);
        world.RestoreDecor(2);
        match.RunUntil(() => player.Client.Decor[1].Gone && !player.Client.Decor[2].Gone, 2, "one piece can come back alone");
        world.Restart();
        Check.That(world.Decor.All(piece => !piece.Broken), "a new match");
    }

    [Test]
    public static void TacticalRoundsStartWithACompleteMap()
    {
        using TestMatch match = Start(
            Enumerable.Range(0, 20).Select(i => Thing("base:chair", -10 + i, 0, 8)),
            new GameSettings { ModeId = "base:tactical", Rules = new Dictionary<string, double> { ["prepare_time"] = 1, ["end_time"] = 1 } });
        match.Join("A", waits: true);
        match.Join("B", waits: true);
        var world = (IScriptWorld)match.Server;
        match.RunUntil(() => world.Phase == "live", 20, "a round");
        Enumerable.Range(0, 20).ToList().ForEach(i => world.BreakDecor(i, Vector3.UnitY, null));
        world.Players[0].Hurt(1000, null);
        match.RunUntil(() => world.Decor.All(piece => !piece.Broken), 20, "the next round");
    }

    [Test]
    public static void LateGuestsOnlyGetWhatIsMissing()
    {
        using TestMatch match = Start(Enumerable.Range(0, 400).Select(i => Thing("base:bottle", -19.5f + (i % 40), 0, 5 + (i / 40))));
        TestPlayer first = match.Join("A");
        var world = (IScriptWorld)match.Server;
        long before = match.Server.BytesSent;
        match.Run(1);
        long quiet = match.Server.BytesSent - before;
        before = match.Server.BytesSent;
        for (int i = 0; i < 400; i += 2)
        {
            world.BreakDecor(i, Vector3.UnitX, null);
        }

        world.AddDecor("base:barrel", new Vector3(1, 0, 2), 45);
        match.Run(1);
        long broken = match.Server.BytesSent - before - quiet;
        Check.That(Enumerable.Range(0, 400).All(i => first.Client.Decor[i].Gone == (i % 2 == 0)), "every second bottle is gone");
        Check.That(broken < 200 * 14, $"{broken} bytes for 200 broken pieces");
        TestPlayer late = match.Join("B");
        match.RunUntil(() => late.Client.Decor.Count == 401 && Enumerable.Range(0, 401).All(i => late.Client.Decor[i].Gone == first.Client.Decor[i].Gone), 2, "the guest sees the same");
        int size = ModMessageFormat.Write(new PacketWriter(), new DecorStateMessage(new DecorField(match.Server.Content.Maps["test:hall"], match.Server.Content.Decor).DescribeGone())).Length;
        Check.That(size == 2, $"{size} bytes if nothing is missing");
        Console.WriteLine($"        {broken} bytes for 200 of 400 pieces, {broken / 200.0:0.0} for each");
    }

    [Test]
    public static void SearchingForHitsIsFast()
    {
        ModContent content = Content(Enumerable.Range(0, 400).Select(i => Thing("base:chair", -19.5f + (i % 40), 0, -9 + (i / 40 * 2.5f))));
        var field = new DecorField(content.Maps["test:hall"], content.Decor);
        var random = new Random(1);
        int hits = 0;
        const int Rays = 20000;
        long started = 0;
        for (int i = -Rays; i < Rays; i++)
        {
            if (i == 0)
            {
                // The first half only warms up the compiler.
                (hits, started) = (0, Stopwatch.GetTimestamp());
            }

            Vector3 direction = Vector3.Normalize(new Vector3(random.NextSingle() - 0.5f, -0.02f, random.NextSingle() - 0.5f));
            hits += field.FindAlong(new Vector3(0, 1.2f, 0), direction, 40).Count;
        }

        double microseconds = Stopwatch.GetElapsedTime(started).TotalMicroseconds / Rays;
        Console.WriteLine($"        {microseconds:0.0} microseconds for a bullet between 400 pieces, {hits / (double)Rays:0.0} hits");
        Check.That(hits > 0 && microseconds < 100, $"{microseconds:0.0} microseconds");
    }

    [Test]
    public static void ScriptsHearAboutDecorationAndCanChangeIt()
    {
        const string Script = """
            game.on("DecorBroken", function(event)
                print("broken " .. event.type .. " by " .. (event.player and event.player:name() or "nobody") .. " at " .. event.position.z)
            end)
            game.on("DecorDamage", function(event)
                if event.type == "base:locker" then event.cancel = true end
                if event.type == "base:crate" then event.damage = 1000 end
            end)
            game.on("MatchStart", function()
                local id = game.add_decor { type = "base:barrel", position = { 0, 0, 7 }, yaw = 90 }
                local pieces = game.decor()
                local kind = game.decor_type("base:gas_bottle")
                print(#pieces .. " pieces, new " .. id .. " " .. pieces[#pieces].type .. " " .. pieces[#pieces].yaw)
                print(kind.name .. " " .. kind.material .. " " .. tostring(kind.explosive) .. " " .. tostring(game.decor_type("x:y")) .. " " .. #game.decor_types())
                local found = game.find_decor({ 0, 0.5, 0 }, { 0, 0, -5 }, 50)
                print("found " .. found.type .. " " .. tostring(game.find_decor({ 0, 0.5, 0 }, { 1, 0, 0 }, 50)) .. " " .. tostring(game.find_decor({ 5, 0.5, 0 }, { 0, 0, -1 }, 50)))
                print(tostring(game.remove_decor(id)) .. " " .. tostring(game.remove_decor(id)) .. " " .. #game.decor())
                game.restore_decor()
                print(#game.decor() .. " again")
                print(select(2, pcall(game.add_decor, { type = "x:y", position = { 0, 0, 0 } })))
                game.break_decor(2, { 0, 1, 0 })
            end)
            """;
        // The last piece stands behind the wall.
        using TestMatch match = Start([Thing("base:crate", 0, 0, -3), Thing("base:locker", 0, 0, -5), Thing("base:mug", 8, 0, -5), Thing("base:mug", 5, 0, -12)], script: Script);
        TestPlayer shooter = Shooter(match, "base:pistol_standard", pitch: -0.05f);
        string log = string.Join('\n', match.Log);
        foreach (string line in (string[])["5 pieces, new 4 base:barrel 90", "found base:crate nil nil", "true false 4", "5 again", "broken base:mug by nobody at -5", "prop.gas_bottle metal true nil", "unknown decoration 'x:y'"])
        {
            Check.That(log.Contains(line, StringComparison.Ordinal), $"'{line}' is missing in:\n{log}");
        }

        shooter.Pitch = -0.25f;
        Fire(match, shooter);
        match.RunUntil(() => Gone(match, 0), 2, "a script makes the crate weak");
        Check.That(match.Log.Any(line => line.Contains("broken base:crate by A at -3", StringComparison.Ordinal)), string.Join('\n', match.Log));
        shooter.Pitch = 0;
        for (int i = 0; i < 10; i++)
        {
            match.Run(0.3);
            Fire(match, shooter);
        }

        Check.That(!Gone(match, 1), "and nobody can break the locker");
    }

    [Test]
    public static void MistakesInDecorationAreExplained()
    {
        const string Good = """{ "id": "test:lamp", "nameKey": "x", "model": "base:assets/props/cone.glb", "size": [0.3, 1, 0.3], "material": "glass" }""";
        Check.That(Load(Good).Decor.Any(entry => entry.Id == "test:lamp" && entry.Kind == DecorMaterial.Glass), "a kind from a mod");
        foreach ((string old, string wrong, string expected) in ((string, string, string)[])
        [
            ("glass", "jelly", "the material 'jelly' does not exist. Possible: wood, metal, glass, plastic, ceramic, cardboard, plant"),
            ("[0.3, 1, 0.3]", "[0.3, 1]", "'size' needs three numbers"),
            ("[0.3, 1, 0.3]", "[0.3, 0, 0.3]", "'size' needs three numbers"),
            ("\"material\"", "\"health\": 0, \"material\"", "'health' must be"),
            ("\"material\"", "\"explosive\": { \"radius\": 900, \"damage\": 1 }, \"material\"", "'explosive' needs"),
            ("cone.glb", "nothing.glb", "nothing.glb' is missing"),
            ("\"nameKey\": \"x\", ", "", "nameKey"),
        ])
        {
            ExpectProblem(() => Load(Good.Replace(old, wrong, StringComparison.Ordinal)), expected);
        }

        ExpectProblem(() => Content([Thing("test:unknown", 0, 0, 0)]), "test:hall: the decoration 'test:unknown' does not exist");
        ExpectProblem(() => Content(Enumerable.Repeat(Thing("base:mug", 0, 0, 0), 1001)), "1001 pieces");

        static ModContent Load(string kind)
        {
            using var mods = new TestMods();
            return mods.Add("test", ("decor/lamp.json", kind)).Load("test");
        }
    }

    [Test]
    public static void DecorationOfAllMapsStandsWhereItShould()
    {
        ModContent content = TestMatch.BaseContent;
        // Maps with furnished rooms hold more
        foreach ((string id, int least, int most) in ((string, int, int)[])[("base:arena", 80, 150), ("base:testhall", 8, 40), ("base:power_plant", 150, 360),
                     ("base:freibad", 130, 360), ("base:karawanserei", 130, 360), ("base:fischerdorf", 130, 360), ("base:switch", 130, 220), ("base:wadi", 130, 360), ("base:pegelturm", 130, 360), ("base:borgo", 130, 360), ("base:freight_yard", 130, 360), ("base:skigebiet", 130, 360), ("base:flugzeughalle", 130, 360), ("base:uboot", 130, 360)])
        {
            GameMap map = content.Maps[id];
            int loose = map.LooseDecor.Count();
            Check.That(loose >= least && loose <= most, $"{id}: {loose} pieces");
            var pieces = new DecorField(map, content.Decor);
            Aabb[] bounds = Enumerable.Range(0, pieces.Count).Select(i => BoundsOf(pieces[i])).ToArray();
            // The windows of vehicles are inside of their collision on purpose.
            for (int i = 0; i < loose; i++)
            {
                DecorPiece piece = pieces[i];
                string name = $"{id}: {piece.Type.Id} at {piece.Position}";
                Check.That(map.IsFree(bounds[i]), $"{name} is inside of a wall");
                bool onGround = map.Boxes.Any(box => MathF.Abs(box.Bounds.Max.Y - piece.Position.Y) < 0.02f && box.Bounds.Overlaps(new Aabb(piece.Position - new Vector3(0.01f, 0.05f, 0.01f), piece.Position + new Vector3(0.01f, 0, 0.01f))));
                bool onPiece = Enumerable.Range(0, pieces.Count).Any(other => pieces[other].Carried.Contains(piece));
                Check.That(onGround != onPiece, $"{name} stands on {(onGround ? "two things" : "nothing")}");
                foreach (SpawnPoint spawn in map.Spawns)
                {
                    Check.That(!bounds[i].Overlaps(PlayerState.BoundsAt(spawn.Position, PlayerState.StandingHeight)), $"{name} is on a starting point");
                }

                foreach (MapZone zone in map.Zones.Where(zone => zone.Name.StartsWith("site_", StringComparison.Ordinal)))
                {
                    Vector3 middle = (zone.Bounds.Min + zone.Bounds.Max) / 2, half = (zone.Bounds.Max - zone.Bounds.Min) / 2;
                    Check.That(!zone.Bounds.Overlaps(bounds[i]) || MathF.Max(MathF.Abs(piece.Position.X - middle.X) / half.X, MathF.Abs(piece.Position.Z - middle.Z) / half.Z) > 0.6f, $"{name} hides the charge");
                }
            }
        }
    }

    [Test]
    public static void NobodyIsStoppedByDecoration()
    {
        using TestMatch match = Start(Enumerable.Range(1, 6).Select(i => Thing("base:locker", 0, 0, -i)));
        TestPlayer player = Shooter(match, "base:knife", pitch: 0);
        player.Buttons = InputButtons.Forward;
        match.RunUntil(() => player.Client.State.Position.Z < -8, 4, "a way through six lockers");
        Check.That(player.Client.LargestCorrection < 0.01f, $"predicted exactly: {player.Client.LargestCorrection}");
    }

    private static Aabb BoundsOf(DecorPiece piece)
    {
        Vector3 half = piece.Type.Extent / 2;
        (float sine, float cosine) = MathF.SinCos(piece.Yaw);
        var reach = new Vector3((MathF.Abs(cosine) * half.X) + (MathF.Abs(sine) * half.Z), half.Y, (MathF.Abs(sine) * half.X) + (MathF.Abs(cosine) * half.Z));
        // A little smaller, because everything touches the ground.
        return new Aabb(piece.Center - reach + new Vector3(0.002f), piece.Center + reach - new Vector3(0.002f));
    }

    internal static string Thing(string type, float x, float y, float z, float yaw = 0) => FormattableString.Invariant($$"""{ "type": "{{type}}", "position": [{{x}}, {{y}}, {{z}}], "yaw": {{yaw}} }""");

    private static ModContent Content(IEnumerable<string> things, string script = "")
    {
        using var mods = new TestMods();
        return mods.Add("test", ("maps/hall.json", $$"""{ "id": "test:hall", {{Hall}}, "decor": [{{string.Join(",\n", things)}}] }"""), ("scripts/main.lua", script)).Load("test");
    }

    internal static TestMatch Start(IEnumerable<string> things, GameSettings? settings = null, string script = "") => new(
        (settings ?? new GameSettings()) with { MapId = "test:hall", SpawnProtectionSeconds = 0, RespawnSeconds = 0.5f }, Content(things, script));

    /// <summary>A player in the middle of the hall who looks towards the wall.</summary>
    internal static TestPlayer Shooter(TestMatch match, string weapon, float pitch)
    {
        TestPlayer player = match.Players.FirstOrDefault() ?? match.Join("A");
        IScriptPlayer own = ((IScriptWorld)match.Server).Players[0];
        own.Position = new Vector3(0, 0.01f, 0);
        Check.That(own.Give(weapon), $"{weapon} in the hands");
        player.Slot = (byte)match.Server.Content.Weapons.All.First(entry => entry.Id == weapon).Slot;
        (player.Yaw, player.Pitch) = (0, pitch);
        match.RunUntil(() => own.Weapon == weapon, 2, $"{weapon} is ready");
        match.Run(0.8);
        return player;
    }

    internal static void Fire(TestMatch match, TestPlayer player)
    {
        player.Buttons = InputButtons.Fire;
        match.Run(0.05);
        player.Buttons = InputButtons.None;
        match.Run(0.15);
    }

    internal static bool Gone(TestMatch match, int index) => ((IScriptWorld)match.Server).Decor[index].Broken;

    private static void ExpectProblem(Action action, string expected)
    {
        try
        {
            action();
        }
        catch (ModException problem)
        {
            Check.That(problem.Message.Contains(expected, StringComparison.Ordinal), $"'{expected}' expected, but: {problem.Message}");
            return;
        }

        Check.That(false, $"no problem found: {expected}");
    }
}
