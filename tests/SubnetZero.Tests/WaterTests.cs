using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Water that rises: its course, swimming, breath, and bots that get out of it.</summary>
internal static class WaterTests
{
    private const float Step = 1 / 64f;
    private const string Basin = """
        { "id": "test:basin", "boxes": [
            { "center": [0, -0.5, 0], "size": [40, 1, 40], "material": "base:concrete" },
            { "center": [-20.5, 5, 0], "size": [1, 12, 42], "material": "base:concrete" }, { "center": [20.5, 5, 0], "size": [1, 12, 42], "material": "base:concrete" },
            { "center": [0, 5, -20.5], "size": [42, 12, 1], "material": "base:concrete" }, { "center": [0, 5, 20.5], "size": [42, 12, 1], "material": "base:concrete" },
            { "center": [12, 2.5, 0], "size": [16, 5, 40], "material": "base:concrete" }
            STAIRS ],
          "spawns": [ { "position": [-10, 0, 0], "yaw": 0 }, { "position": [-12, 0, 6], "yaw": 0 }, { "position": [10, 5, 0], "yaw": 0 }, { "position": [14, 5, 6], "yaw": 0 } ],
          "nameKey": "basin", "water": WATER }
        """;

    /// <summary>A low and a high part with stairs in between.</summary>
    private static string BasinJson(string water)
    {
        IEnumerable<string> stairs = Enumerable.Range(0, 20).Select(i =>
            FormattableString.Invariant($$""", { "center": [{{-5.8f + (i * 0.5f)}}, {{(i + 1) * 0.125f}}, 0], "size": [0.5, {{(i + 1) * 0.25f}}, 4], "material": "base:concrete" }"""));
        return Basin.Replace("STAIRS", string.Concat(stairs)).Replace("WATER", water);
    }

    private static readonly GameMap m_Pool = GameMap.Parse("pool", BasinJson("""{ "start": -0.5, "steps": [4.6] }"""));

    [Test]
    public static void AMapWithHolesKeepsItsWaterAndFloors()
    {
        GameMap map = GameMap.Parse("test:both", """
            { "boxes": [ { "center": [0, -0.5, 0], "size": [20, 1, 20], "material": "base:floor" }, { "center": [0, 1.5, 0], "size": [20, 3, 0.4], "material": "base:brick" } ],
              "spawns": [ { "position": [5, 0, 5], "yaw": 0 } ], "floors": [0, 5], "water": { "start": -0.4, "steps": [2], "last": 3 }, "pools": [ { "center": [5, 0, 5], "size": [2, 1, 2] } ],
              "breaches": [ { "kind": "brick", "center": [0, 1.2, 0], "size": [2, 2.4, 0.4] } ] }
            """).WithMaterials(_ => (0, 1));
        GameMap broken = map.WithStages([2]);
        Check.That(broken.Boxes.Count > map.Boxes.Count, "there is a hole");
        Check.That(map.Water is not null && broken.Water == map.Water, "the water still rises");
        Check.That(map.Floors.Count == 2 && broken.Floors.Count == 2, "the storeys are still known");
        Check.That(map.Pools.Count == 1 && broken.Pools.Count == 1, "the pool is still there");
    }

    [Test]
    public static void AMapWithHolesKeepsItsLook()
    {
        GameMap map = GameMap.Parse("test:look", """
            { "boxes": [ { "center": [0, -0.5, 0], "size": [20, 1, 20], "material": "base:floor" }, { "center": [0, 1.5, 0], "size": [20, 3, 0.4], "material": "base:brick" } ],
              "spawns": [ { "position": [5, 0, 5], "yaw": 0 } ], "looks": { "base:brick": "base:brick_photo" },
              "details": [ { "model": "assets/details/weed_shrub.glb", "position": [2, 0, 2] }, { "model": "assets/details/site_fence.glb", "position": [4, 0, 2], "lean": 90, "stretch": 1.2 } ],
              "breaches": [ { "kind": "brick", "center": [0, 1.2, 0], "size": [2, 2.4, 0.4] } ] }
            """).WithMaterials(_ => (0, 1));
        GameMap broken = map.WithStages([2]);
        Check.That(broken.Boxes.Count > map.Boxes.Count, "there is a hole");
        Check.That(map.LookOf("base:brick") == "base:brick_photo" && broken.LookOf("base:brick") == "base:brick_photo", "the walls look the same");
        Check.That(map.Details.Count == 2 && broken.Details.Count == 2, "the small things are still there");
        Check.That(map.Details[0] is { Lean: 0, Stretch: 1 } && map.Details[1] is { Lean: > 1.57f and < 1.58f, Stretch: 1.2f }, "one of them leans and is longer");
    }

    [Test]
    public static void TheWaterFollowsItsPlan()
    {
        var plan = new WaterPlan { Start = -0.4f, Steps = [4.6f, 9.6f, 14.6f, 19.6f, 24.6f], Last = 26.4f };
        void At(double seconds, float level, WaterPhase phase, float next, bool toTheEnd = false)
        {
            WaterMoment moment = plan.At(seconds, toTheEnd);
            Check.That(Math.Abs(moment.Level - level) < 0.01f && moment.Phase == phase && Math.Abs(moment.Next - next) < 0.01f, $"at {seconds} s: {moment}");
        }

        At(0, -0.4f, WaterPhase.Still, 45);
        At(50, -0.4f, WaterPhase.Warning, 10);
        At(80, 2.1f, WaterPhase.Rising, 20);
        // The times on the drawn plan: 1:40, 2:55, 4:10, 5:25, 6:40 and 7:55.
        foreach ((double seconds, float level) in new[] { (100d, 4.6f), (175d, 9.6f), (250d, 14.6f), (325d, 19.6f) })
        {
            At(seconds, level, WaterPhase.Still, 20);
        }

        At(400, 24.6f, WaterPhase.Still, 80);
        At(401, 24.6f, WaterPhase.Still, 19, toTheEnd: true);
        At(475, 26.4f, WaterPhase.Still, 0, toTheEnd: true);
        At(9999, 26.4f, WaterPhase.Still, 0, toTheEnd: true);
        At(510, 12.1f, WaterPhase.Draining, 30);
        At(540 + 80, 2.1f, WaterPhase.Rising, 20);
        for (double t = 0; t < 1200; t += 0.5)
        {
            (WaterMoment a, WaterMoment b) = (plan.At(t, false), plan.At(t + 0.01, false));
            Check.That(Math.Abs(b.Level - a.Level - (a.Speed * 0.01f)) < 0.01f, $"no jumps, at {t}");
        }

        foreach (string bad in new[] { "{}", """{ "steps": [3, 2] }""", """{ "steps": [3], "rise": 0 }""", """{ "steps": [3], "last": 2 }""" })
        {
            bool refused = false;
            try
            {
                GameMap.Parse("bad", BasinJson(bad));
            }
            catch (Exception exception) when (exception is System.IO.InvalidDataException or ModException)
            {
                refused = true;
            }

            Check.That(refused, $"refused: {bad}");
        }
    }

    [Test]
    public static void WadingIsSlowAndSwimmingFloats()
    {
        float Way(float water, InputButtons buttons = InputButtons.Forward)
        {
            PlayerState state = Swimmer(new Vector3(-12, 0, 15), water);
            Move(ref state, buttons, 0.5f);
            float from = state.Position.Z;
            Move(ref state, buttons, 2);
            return MathF.Abs(state.Position.Z - from) / 2;
        }

        float dry = Way(-1);
        Check.Near(Way(0.5f) / dry, 0.75f, 0.02f, "to the knees a quarter slower");
        Check.Near(Way(1.24f) / dry, 0.5f, 0.03f, "to the chest half as fast");
        Check.That(Way(3) is > 2.5f and < 3.5f, $"swims {Way(3)} m/s");

        PlayerState resting = Swimmer(new Vector3(-12, 0, 0), 4);
        Move(ref resting, InputButtons.None, 12);
        Check.That(!resting.HeadUnderWater && resting.WaterDepth is > 1.3f and < 1.6f, $"rises by itself and rests with the eyes above, {resting.WaterDepth}");
        PlayerState diver = resting;
        Move(ref diver, InputButtons.Crouch, 1.5f);
        Check.That(diver.HeadUnderWater && diver.WaterDepth > 3, $"dives, {diver.WaterDepth}");
        Move(ref diver, InputButtons.Jump, 2);
        Check.That(!diver.HeadUnderWater && diver.WaterDepth > 1.2f, $"comes up again and does not jump out, {diver.WaterDepth}");
        float highest = -10;
        Move(ref diver, InputButtons.Jump, 3, state => highest = MathF.Max(highest, state.Position.Y - state.WaterLevel));
        Check.That(highest < -1.2f, $"nobody walks on water, {highest}");
    }

    [Test]
    public static void SwimmersGetOutAndFallsEndInWater()
    {
        // The edge of the upper floor is at 5, the water at 4.6.
        PlayerState state = Swimmer(new Vector3(2, 3.1f, 12), 4.6f);
        Move(ref state, InputButtons.Forward | InputButtons.Jump, 3, yaw: -MathF.PI / 2, stop: moved => moved.OnGround && moved.Position.Y > 4.9f);
        Check.That(state.OnGround && state.Position.Y > 4.9f && state.Position.X > 4, $"climbs over an edge, {state.Position}");
        state = Swimmer(new Vector3(2, 1.5f, 12), 3);
        Move(ref state, InputButtons.Forward | InputButtons.Jump, 3, yaw: -MathF.PI / 2);
        Check.That(state.Position.Y < 2, $"but not over one that is two meters up, {state.Position}");

        // From high above into three meters of water.
        state = Swimmer(new Vector3(-12, 10, 0), 3);
        state.OnGround = false;
        float hardest = 0;
        float falling = 0;
        Move(ref state, InputButtons.None, 4, moved =>
        {
            hardest = moved.OnGround ? MathF.Max(hardest, falling) : hardest;
            falling = -moved.Velocity.Y;
        });
        Check.That(hardest < 11.5f, $"the water catches a fall, {hardest}");
    }

    [Test]
    public static void BulletsLoseTheirForceInWater()
    {
        WeaponCatalog weapons = TestMatch.BaseContent.Weapons;
        Weapon rifle = weapons[weapons.NumberOf("base:rifle_allround")];
        TraceResult Shoot(float water, float distance) => HitTest.Trace(m_Pool, new Vector3(-12, 1.2f, 0), Vector3.UnitZ, rifle, [new PlayerPose(7, new Vector3(-12, 0, distance), false)], water);
        float dry = Shoot(-1, 3).Damage;
        Check.That(Shoot(1, 3).Damage == dry, "above the surface nothing changes");
        Check.That(Shoot(4, 3) is { PlayerId: 7 } wet && wet.Damage < dry * 0.25f && wet.Damage > 0, $"three meters of water, {Shoot(4, 3).Damage} of {dry}");
        Check.That(Shoot(4, 8) is { PlayerId: 0 } gone && gone.End.Z < 6.5f, "stops after six meters");
        Vector3 down = Vector3.Normalize(new Vector3(0, -1, 0.2f));
        TraceResult above = HitTest.Trace(m_Pool, new Vector3(-12, 9, 0), down, rifle, [], 8);
        Check.That(above.End.Y is > 1.9f and < 2.3f, $"six meters below the surface, {above.End.Y}");
    }

    [Test]
    public static void WithoutAirPlayersDrown()
    {
        using TestMatch match = Flooded(level: 4);
        TestPlayer a = match.Join("A"), b = match.Join("B");
        IReadOnlyList<IScriptPlayer> players = ((IScriptWorld)match.Server).Players;
        players[0].Position = new Vector3(-12, 0.01f, 0);
        players[1].Position = new Vector3(-12, 0.01f, 8);
        (a.Buttons, b.Buttons) = (InputButtons.Crouch, InputButtons.Crouch);
        match.Run(2.5);
        Check.That(a.Client.Own.Air is > 0.02f and < 0.4f && a.Client.Health == 100, $"holds the breath, {a.Client.Own.Air}");
        a.Buttons = InputButtons.Jump;
        match.Run(2.5);
        Check.That(a.Client.Own.Air == 1 && a.Client.Health == 100, $"breathes again, {a.Client.Own.Air}");
        Check.That(b.Client.Own.Air == 0 && b.Client.Health is < 100 and > 0, $"without air it hurts, {b.Client.Health}");
        match.Run(6);
        Check.That(b.Hits.Any(hit => hit is { Killed: true, Zone: HitZone.Drowned, ShooterId: 0 } && hit.VictimId == b.Client.Session.PlayerId), "drowned by accident");
        Check.That(players[0].Kills == 0 && a.Client.LargestCorrection < 0.05f, $"server and client agree, {a.Client.LargestCorrection}");
    }

    [Test]
    public static void WhoeverPushedSomebodyUnderGetsTheKill()
    {
        using TestMatch match = Flooded(level: 4);
        TestPlayer a = match.Join("A"), b = match.Join("B");
        IReadOnlyList<IScriptPlayer> players = ((IScriptWorld)match.Server).Players;
        players[0].Position = new Vector3(10, 5.01f, 0);
        players[1].Position = new Vector3(-12, 0.01f, 8);
        b.Buttons = InputButtons.Crouch;
        players[1].Hurt(10, players[0]);
        match.RunUntil(() => players[0].Kills == 1, 13, "the kill counts for the one who hit last");
        match.Run(0.3);
        Check.That(b.Hits.Any(hit => hit is { Killed: true, Zone: HitZone.Drowned } && hit.ShooterId == a.Client.Session.PlayerId), "and everybody is told so");
    }

    [Test]
    public static void ServerAndClientsShareTheWater()
    {
        using TestMatch match = Flooded(level: 4.6f, """{ "start": -0.5, "steps": [4.6], "dry": 1, "rise": 10, "warn": 0.5, "wait": 0, "stay": 1, "drain": 5 }""", clock: null);
        TestPlayer a = match.Join("A", delayMs: 40, jitterMs: 10);
        ((IScriptWorld)match.Server).Players[0].Position = new Vector3(-12, 0.01f, 15);
        match.Run(0.5);
        a.Client.ResetCorrection();
        a.Buttons = InputButtons.Forward | InputButtons.Jump;
        var phases = new HashSet<WaterPhase>();
        match.Run(8, () => phases.Add(a.Client.Water));
        Check.That(phases.Contains(WaterPhase.Rising), "the client knows that it rises");
        Check.Near(a.Client.State.WaterLevel, match.Server.WaterLevel, 0.15f, "the same height");
        Check.That(a.Client.State.Swims && !a.Client.State.HeadUnderWater, $"was lifted by it, {a.Client.State.WaterDepth}");
        Check.That(a.Client.LargestCorrection < 0.1f, $"without corrections, {a.Client.LargestCorrection}");
    }

    [Test]
    public static void NobodyStartsInTheWaterAndTheRulesCanStopIt()
    {
        using (TestMatch match = Flooded(level: 4.6f))
        {
            for (int i = 0; i < 4; i++)
            {
                TestPlayer player = match.Join($"P{i}");
                Check.That(player.Client.State.Position.Y > 4.9f, $"starts above, {player.Client.State.Position}");
            }

            // The highest step of the stairs lies ten centimeters below the surface, and wet feet are allowed.
            Check.That(Enumerable.Range(0, 50).SelectMany(_ => ((IScriptWorld)match.Server).FindPlaces(20, 1)).All(place => place.Y > 4.6f - 0.3f), "things appear above as well");
        }

        using TestMatch dry = Flooded(level: 4.6f, rules: new() { ["water"] = 0 });
        dry.Join("A");
        Check.That(dry.Server.Water is null && !float.IsFinite(dry.Players[0].Client.State.WaterLevel), "the host can switch it off");
    }

    [Test]
    public static void BotsClimbBeforeTheWaterComes()
    {
        ModContent content = Content("""{ "start": -0.5, "steps": [4.6], "dry": 30, "stay": 200 }""");
        using var server = new GameServer(Settings(new()) with { Bots = 6, KillLimit = 0, TimeLimitSeconds = 0 }, content, new FakeSocket()) { BotsWithoutPlayers = true };
        int drowned = 0;
        int low = 0;
        for (int i = 0; i < 64 * 90; i++)
        {
            server.Step();
            foreach (IScriptPlayer player in ((IScriptWorld)server).Players.Where(player => player.Alive))
            {
                bool under = player.Position.Y + 1.5f < server.WaterLevel;
                drowned += under ? 1 : 0;
                low += server.Water is { Phase: WaterPhase.Still, Level: < 0 } && player.Position.Y < 1 ? 1 : 0;
            }
        }

        Check.That(low > 1000, $"before that they use the lower part, {low}");
        Check.That(drowned < 64 * 5, $"nearly nobody stays down there, {drowned / 64f} s below the surface");
    }

    /// <summary>The whole plan of the real map: up to the roof, and down again when the water drains.</summary>
    [Test]
    public static void BotsPlayInTheTowerWhileTheWaterRises()
    {
        foreach (string mode in new[] { "base:team_deathmatch", "base:king_of_the_hill" })
        {
            var log = new List<string>();
            using GameServer server = BotTests.Start(new GameSettings { MapId = "base:pegelturm", ModeId = mode, Bots = 10, KillLimit = 0, TimeLimitSeconds = 0 }, log);
            IScriptWorld world = server;
            int under = 0, high = 0, kills = 0, before = 0;
            var still = new Dictionary<string, (Vector3 Position, double Since)>();
            (double Seconds, Vector3 Where, float Level) longest = default;
            for (int second = 0; second < 590; second++)
            {
                BotTests.Run(server, 1);
                int now = world.Players.Sum(bot => bot.Kills);
                kills += Math.Max(0, now - before);
                before = now;
                foreach (IScriptPlayer bot in world.Players.Where(bot => bot.Alive))
                {
                    under += bot.Position.Y + 1.5f < server.WaterLevel ? 1 : 0;
                    high += bot.Position.Y > 24 ? 1 : 0;
                    if (!still.TryGetValue(bot.Name, out var last) || Vector3.Distance(last.Position, bot.Position) > 1)
                    {
                        still[bot.Name] = (bot.Position, world.Time);
                    }
                    else if (world.Time - last.Since > longest.Seconds)
                    {
                        longest = (world.Time - last.Since, bot.Position, server.WaterLevel);
                    }
                }
            }

            Console.WriteLine($"        {mode}: {kills} kills, {under} s below the surface, {high} s on the roof, longest stand {longest}");
            Check.That(log.Count == 0, string.Join("\n", log.Take(5)));
            Check.That(kills > 60, $"{mode}: {kills} kills");
            Check.That(high > 300, $"{mode}: they get to the roof");
            Check.That(under < 200, $"{mode}: {under} of 5900 seconds below the surface");
        }
    }

    private static PlayerState Swimmer(Vector3 position, float water)
    {
        var state = new PlayerState { Position = position, OnGround = true, Modifiers = MovementModifiers.None, WaterLevel = water };
        return state;
    }

    private static void Move(ref PlayerState state, InputButtons buttons, float seconds, Action<PlayerState>? each = null, float yaw = 0, Func<PlayerState, bool>? stop = null)
    {
        for (int i = 0; i < seconds / Step && stop?.Invoke(state) != true; i++)
        {
            PlayerMovement.Step(ref state, new PlayerInput((uint)i, buttons, yaw, 0, 0), m_Pool, new MovementSettings(), Step);
            each?.Invoke(state);
        }
    }

    private static ModContent Content(string water)
    {
        using var mods = new TestMods();
        return mods.Add("test", ("maps/basin.json", BasinJson(water)), ("loca/en.json", """{ "basin": "Basin", "mod.test.name": "Test" }"""), ("loca/de.json", """{ "basin": "Becken", "mod.test.name": "Test" }""")).Load("test");
    }

    private static GameSettings Settings(Dictionary<string, double> rules) => TestMatch.Defaults with { MapId = "test:basin", Rules = new Dictionary<string, double>(rules) { ["air_time"] = 3 } };

    /// <param name="clock">Seconds into the plan. Null for the beginning.</param>
    private static TestMatch Flooded(float level, string? water = null, double? clock = 65, Dictionary<string, double>? rules = null)
    {
        water ??= FormattableString.Invariant($$"""{ "start": -0.5, "steps": [{{level}}], "dry": 1, "warn": 0, "rise": 1, "stay": 3000 }""");
        var match = new TestMatch(Settings(rules ?? []), Content(water));
        if (clock is double seconds)
        {
            match.Server.Step();
            match.Server.SetWaterClock(seconds);
            match.Server.Step();
        }

        return match;
    }
}
