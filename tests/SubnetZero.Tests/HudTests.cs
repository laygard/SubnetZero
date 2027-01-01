using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>What the display is based on: directions of hits, the small map, watching others and reasons in the shop.</summary>
internal static class HudTests
{
    private const float Quarter = MathF.PI / 2;

    [Test]
    public static void DirectionsOfHitsAreShownWhereTheyComeFrom()
    {
        var victim = new Vector3(3, 0, -2);
        // Yaw 0 looks along -z, so +x is on the right.
        foreach ((Vector3 way, float expected) in new[] { (new Vector3(0, 1, -5), 0), (new Vector3(5, 0, 0), Quarter), (new Vector3(-5, 2, 0), -Quarter), (new Vector3(5, 0, -5), Quarter / 2) })
        {
            float bearing = HitDirection.Bearing(victim, victim + way)!.Value;
            Check.Near(HitDirection.OnScreen(bearing, 0), expected, 0.001f, $"from {way}");
            // Whoever turns towards it has it straight ahead.
            Check.Near(HitDirection.OnScreen(bearing, bearing), 0, 0.001f, "after turning around");
        }

        Check.Near(MathF.Abs(HitDirection.OnScreen(HitDirection.Bearing(victim, victim + new Vector3(0, 0, 4))!.Value, 0)), MathF.PI, 0.001f, "from behind");
        Check.That(HitDirection.Bearing(victim, null) is null && HitDirection.Bearing(victim, victim + new Vector3(0.1f, 3, 0)) is null, "no direction");
    }

    [Test]
    public static void OnlyTheVictimLearnsTheDirectionOfAHit()
    {
        using var match = new TestMatch(TestMatch.Defaults with { MaxHealth = 1000 });
        (TestPlayer a, TestPlayer b, TestPlayer c) = (match.Join("A"), match.Join("B"), match.Join("C"));
        IScriptWorld world = match.Server;
        world.Players[0].Position = new Vector3(-10, 0.001f, 0);
        world.Players[1].Position = new Vector3(-17, 0.001f, 0);
        world.Players[2].Position = new Vector3(-17, 0.001f, 10);
        match.Run(0.4);
        match.RunUntil(() =>
        {
            a.Buttons = a.AimAt(b.Client.Session.PlayerId, 1.1f) ? InputButtons.Fire : InputButtons.None;
            return b.Hits.Count > 0 && a.Hits.Count > 0 && c.Hits.Count > 0;
        }, 5, "everybody hears of the hit");
        Check.That(b.Hits[0].From is float, "the victim is told where it came from");
        Check.Near(HitDirection.OnScreen(b.Hits[0].From!.Value, 0), Quarter, 0.05f, "the shot came from +x");
        Check.That(a.Hits[0].From is null && c.Hits[0].From is null, "nobody else is");
        Check.That(!b.Hits[0].Armored, "without a vest");
    }

    [Test]
    public static void ExplosionsAndFireHaveADirectionAndAFallHasNone()
    {
        using var match = new TestMatch(TestMatch.Defaults with { MaxHealth = 1000 });
        TestPlayer a = match.Join("A");
        IScriptWorld world = match.Server;
        world.Players[0].Position = new Vector3(-17, 0.001f, 0);
        match.Run(0.2);
        match.Server.Explode(new Vector3(-17, 0.2f, 3), 8, 50, null);
        match.RunUntil(() => a.Hits.Count == 1, 1, "explosion");
        Check.Near(MathF.Abs(HitDirection.OnScreen(a.Hits[0].From!.Value, 0)), MathF.PI, 0.05f, "explosion behind the player");
        match.Server.Explode(new Vector3(-17, 0.2f, 0), 8, 50, null);
        match.RunUntil(() => a.Hits.Count == 2, 1, "explosion at the feet");
        Check.That(a.Hits[1].From is null, "right below the player there is no direction");
        world.Players[0].Hurt(5, null);
        match.RunUntil(() => a.Hits.Count == 3, 1, "damage by a script");
        Check.That(a.Hits[2].From is null, "a script names no place");
    }

    [Test]
    public static void BurningGroundShowsWhereItIs()
    {
        using var match = new TestMatch(new GameSettings { ModeId = "base:tactical", MapId = "base:testhall", SpawnProtectionSeconds = 0, MaxHealth = 1000, Rules = new Dictionary<string, double> { ["start_money"] = 9000, ["buy_time"] = 2 } });
        (TestPlayer a, TestPlayer b) = (match.Join("A"), match.Join("B"));
        IScriptWorld world = match.Server;
        match.RunUntil(() => a.Client.Phase == "buy" && a.Client.Own.ShopOpen, 20, "shop");
        a.Client.Buy("base:grenade_molotov");
        match.RunUntil(() => a.Client.Phase == "live", 40, "round");
        world.Players[0].Position = new Vector3(-12, 0.001f, 0);
        world.Players[1].Position = new Vector3(-15, 0.001f, 14);
        a.Yaw = Quarter;
        a.Pitch = -0.9f;
        a.Slot = 4;
        match.Run(0.6);
        a.Slot = 0;
        a.Buttons = InputButtons.Fire | InputButtons.Zoom;
        match.Run(0.1);
        a.Buttons = InputButtons.None;
        FireMessage? fire = null;
        match.RunUntil(() =>
        {
            while (fire is null && a.Client.TryGetMessage(out ServerMessage? message))
            {
                fire = message as FireMessage;
            }

            return fire is not null;
        }, 5, "fire");
        world.Players[0].Position = fire!.Position + new Vector3(1.2f, 0, 0) with { Y = 0.001f };
        a.Hits.Clear();
        match.RunUntil(() => a.Hits.Any(hit => hit.From is float), 2, "burning");
        Check.Near(HitDirection.OnScreen(a.Hits.First(hit => hit.From is float).From!.Value, 0), -Quarter, 0.35f, "the middle of the fire is on the left");
        Check.That(b.Client.Alive, "the other one is not involved");
    }

    [Test]
    public static void VestsAreReportedToTheShooter()
    {
        using var match = new TestMatch(new GameSettings { ModeId = "base:tactical", MapId = "base:testhall", SpawnProtectionSeconds = 0, Rules = new Dictionary<string, double> { ["buy_time"] = 1 } });
        (TestPlayer a, TestPlayer b) = (match.Join("A"), match.Join("B"));
        match.RunUntil(() => a.Client.Phase == "live", 60, "round");
        IScriptWorld world = match.Server;
        world.Players[0].Position = new Vector3(-10, 0.001f, 0);
        world.Players[1].Position = new Vector3(-17, 0.001f, 0);
        world.Players[1].Armor = 100;
        match.Run(0.4);
        int ticks = 0;
        match.RunUntil(() =>
        {
            bool visible = a.AimAt(b.Client.Session.PlayerId, 1.1f);
            a.Buttons = visible && ticks++ % 20 == 0 ? InputButtons.Fire : InputButtons.None;
            return a.Hits.Count > 0;
        }, 5, "hit");
        Check.That(a.Hits[0] is { Armored: true, Zone: HitZone.Chest or HitZone.Stomach }, $"{a.Hits[0]}");
        Check.That(a.Client.Own.RespawnSeconds == 0, "alive");
    }

    [Test]
    public static void TheTimeUntilTheNextLifeIsKnown()
    {
        using var match = new TestMatch(TestMatch.Defaults with { RespawnSeconds = 2 });
        TestPlayer a = match.Join("A");
        Check.That(a.Client.Own.RespawnSeconds == 0, "nothing to wait for");
        ((IScriptWorld)match.Server).Players[0].Hurt(1000, null);
        match.RunUntil(() => !a.Client.Alive, 1, "dead");
        Check.That(a.Client.Own.RespawnSeconds is > 1.5f and <= 2, $"{a.Client.Own.RespawnSeconds} s");
        match.Run(1);
        Check.That(a.Client.Own.RespawnSeconds is > 0.5f and < 1.2f, $"{a.Client.Own.RespawnSeconds} s after one second");
    }

    [Test]
    public static void TheSmallMapShowsOnlyWhatThePlayerCanKnow()
    {
        GameMap map = TestMatch.BaseContent.Maps["base:testhall"];
        var eye = new Vector3(-10, 1.65f, 0);
        PlayerSnapshot At(ushort id, float x, float z, byte team = 2, bool alive = true) => new(id, new Vector3(x, 0, z), 0, 0, false, alive, team, false, 0);
        var west = new RadarView(eye, Quarter, 0, 0.8f, 0.5f);
        var radar = new Radar();
        IReadOnlyList<RadarDot> Look(PlayerSnapshot player, RadarView view, double now = 0, bool disguised = false) => radar.Update(map, [player], 1, _ => disguised, view, now);

        Check.That(Look(At(5, -17, 0), west).Single() is { PlayerId: 5, Friend: false, Age: 0 }, "in plain view");
        Check.That(Look(At(5, 5, 14), west, 1).Single() is { Age: 1 } old && old.Position.X == -17, "a moment later still at the place where it was seen, not where it is now");
        Check.That(Look(At(5, 5, 14), west, 2).Count == 0, "then forgotten");
        Check.That(Look(At(5, -17, 0), west with { Yaw = -Quarter }, 3).Count == 0, "behind the back");
        Check.That(Look(At(5, -17, 0), west with { Pitch = 1.2f }, 3).Count == 0, "looking at the ceiling");
        Check.That(Look(At(5, -17, 0), west with { Blind = true }, 3).Count == 0, "blinded");
        Check.That(Look(At(5, -17, 0), west with { Smoke = place => MathF.Abs(place.X + 13) < 1 ? 0.9f : 0 }, 3).Count == 0, "behind smoke");
        Check.That(Look(At(5, -17, 0), west, 3, disguised: true).Count == 0, "disguised as an object");
        Check.That(Look(At(5, -17, 0, alive: false), west, 3).Count == 0, "dead");
        Check.That(Look(At(5, 17, 14, team: 1), west, 3).Single().Friend, "friends are always there");
        Check.That(radar.Update(map, [At(5, 17, 14, team: 0)], 0, _ => false, west, 3).Count == 0, "without teams nobody is a friend");

        // Cross-check with a wall: the same distance, once free and once not.
        var behindWall = new RadarView(new Vector3(-4.6f, 1.65f, -9), -Quarter, 0, 0.8f, 0.5f);
        Check.That(!Radar.CanSee(map, At(6, -3.4f, -9), behindWall) && Radar.CanSee(map, At(6, -5.8f, -9), behindWall with { Yaw = Quarter }), "a wall is a wall");
    }

    [Test]
    public static void TheDeadDoNotSpyForTheirTeam()
    {
        PlayerSnapshot Player(ushort id, byte team, bool alive = true) => new(id, default, 0, 0, false, alive, team, false, 0);
        PlayerSnapshot[] round = [Player(9, 2), Player(3, 1), Player(7, 1), Player(4, 2), Player(5, 1, alive: false)];
        IReadOnlyList<PlayerSnapshot> choices = SpectatorRules.Choices(round, 1);
        Check.That(choices.Select(player => player.PlayerId).SequenceEqual(new ushort[] { 3, 7 }), "only living friends");
        Check.That(!SpectatorRules.MayFly(round, 1, respawn: false, secret: false), "no free camera while a friend lives");
        PlayerSnapshot[] lost = [Player(9, 2), Player(3, 1, alive: false), Player(4, 2)];
        Check.That(SpectatorRules.Choices(lost, 1).Select(player => player.PlayerId).SequenceEqual(new ushort[] { 4, 9 }), "then the others");
        Check.That(SpectatorRules.MayFly(lost, 1, respawn: false, secret: false), "nobody is left who could be told");
        Check.That(!SpectatorRules.MayFly(lost, 0, respawn: false, secret: true), "never with secret roles");
        Check.That(!SpectatorRules.MayFly(lost, 0, respawn: false, secret: false), "not in rounds without teams");
        Check.That(SpectatorRules.MayFly(round, 1, respawn: true, secret: false), "with a quick return it does no harm");

        Check.That(SpectatorRules.Step(choices, 0, 0) == 3 && SpectatorRules.Step(choices, 3, 1) == 7 && SpectatorRules.Step(choices, 7, 1) == 3 && SpectatorRules.Step(choices, 3, -1) == 7, "around in both directions");
        Check.That(SpectatorRules.Step(choices, 7, 0) == 7 && SpectatorRules.Step(choices, 5, 0) == 7 && SpectatorRules.Step(choices, 8, 1) == 3, "goes on when somebody dies");
        Check.That(SpectatorRules.Step([], 3, 1) == 0, "nobody left");
    }

    [Test]
    public static void LivingPlayersAreOnlyCountedWhereNothingIsGivenAway()
    {
        Dictionary<string, GameModeInfo> modes = TestMatch.BaseContent.Modes.ToDictionary(mode => mode.Key, mode => mode.Value);
        RosterEntry Entry(ushort id, byte team) => new(id, $"{id}", team, 0, 0, 0, false);
        PlayerSnapshot Player(ushort id, byte team, bool alive) => new(id, default, 0, 0, false, alive, team, false, 0);
        RosterEntry[] roster = [Entry(1, 1), Entry(2, 1), Entry(3, 2), Entry(4, 2), Entry(5, 2)];
        PlayerSnapshot[] others = [Player(2, 1, false), Player(3, 2, true), Player(4, 2, true), Player(5, 2, false)];
        Check.That(LivingPlayers.Count(modes["base:tactical"], roster, others, 1, true) == new LivingPlayers((1, 2), (2, 3)), "both teams");
        Check.That(LivingPlayers.Count(modes["base:tactical"], roster, others, 1, false) == new LivingPlayers((0, 2), (2, 3)), "dead oneself");
        Check.That(LivingPlayers.Count(modes["base:ttt"], roster, others, 1, true) is null, "secret");
        Check.That(LivingPlayers.Count(modes["base:deathmatch"], roster, others, 1, true) is null, "quick return");
    }

    [Test]
    public static void TheShopNamesTheSameReasonsAsTheServer()
    {
        using var match = new TestMatch(new GameSettings
        {
            ModeId = "base:tactical", MapId = "base:testhall", BannedWeapons = ["base:rifle_budget"],
            Rules = new Dictionary<string, double> { ["start_money"] = 5000, ["buy_time"] = 30 },
        });
        TestPlayer a = match.Join("A");
        match.Join("B");
        match.RunUntil(() => a.Client.Phase == "buy" && a.Client.Own.ShopOpen, 20, "shop");
        string? Advice(string id) => ShopAdvice.Problem(a.Client.Weapons[a.Client.Weapons.NumberOf(id)], a.Client.Weapons, a.Client.State, a.Client.Own, a.Client.BannedWeapons);
        string? Answer(string id)
        {
            while (a.Client.TryGetMessage(out _))
            {
            }

            a.Client.Buy(id);
            string? notice = null;
            match.Run(0.3, () =>
            {
                while (a.Client.TryGetMessage(out ServerMessage? message))
                {
                    notice = message is NoticeMessage text ? text.Text : notice;
                }
            });
            return notice;
        }

        foreach ((string id, string? expected) in new (string, string?)[]
        {
            ("base:rifle_budget", "shop.banned"), ("base:pistol_standard", "shop.owned"), ("base:rifle_heavy", null), ("base:sniper_heavy", "shop.no_money"),
            ("base:grenade_flash", null), ("base:grenade_flash", null), ("base:grenade_flash", null), ("base:grenade_flash", "shop.owned"), ("base:grenade_smoke", null), ("base:grenade_decoy", null), ("base:grenade_smoke", "shop.full"), ("base:grenade_molotov", "shop.full"),
        })
        {
            string? advice = Advice(id);
            string? answer = Answer(id);
            Check.That(advice == expected && answer == expected, $"{id}: expected {expected}, the display says {advice}, the server {answer}");
        }

        ItemInfo vest = a.Client.Content.Items.First(item => item.Id == "base:vest");
        Check.That(ShopAdvice.Problem(vest, a.Client.Own) is null, "enough for a vest");
        Answer("base:vest");
        Check.That(ShopAdvice.Problem(vest, a.Client.Own) == "shop.owned" && Answer("base:vest") == "shop.owned", "already worn");
        Check.That(ShopAdvice.Problem(vest, a.Client.Own with { ShopOpen = false }) == "shop.closed", "too late");
        Weapon rifle = a.Client.Weapons[a.Client.Weapons.NumberOf("base:rifle_allround")];
        Check.That(ShopAdvice.Problem(rifle, a.Client.Weapons, a.Client.State, a.Client.Own, [], otherSide: true) == "shop.other_side", "weapon of the opponents");
    }

    [Test]
    public static void ValuesOfWeaponsCanBeCompared()
    {
        WeaponCatalog weapons = TestMatch.BaseContent.Weapons;
        float Share(string id, string key) => WeaponFacts.Of(weapons[weapons.NumberOf($"base:{id}")]).Single(fact => fact.Key == key).Share;
        foreach (Weapon weapon in weapons.All)
        {
            IReadOnlyList<WeaponFact> facts = WeaponFacts.Of(weapon);
            Check.That(facts.Count is >= 1 and <= 6 && facts.All(fact => fact.Share is >= 0 and <= 1 && fact.Value.Length > 0), $"{weapon.Id}: {string.Join(", ", facts)}");
        }

        Check.That(Share("sniper_heavy", "facts.damage") > Share("rifle_allround", "facts.damage"), "damage");
        Check.That(Share("sniper_heavy", "facts.accuracy") > Share("smg_fast", "facts.accuracy"), "a scope counts");
        Check.That(Share("sniper_heavy", "facts.far") > Share("smg_fast", "facts.far"), "far away");
        Check.That(Share("rifle_allround", "facts.far") > Share("shotgun_pump", "facts.middle"), "a shotgun is weak even at a middle distance");
        Check.That(Share("smg_fast", "facts.rate") > Share("rifle_burst", "facts.rate") && Share("rifle_burst", "facts.rate") > Share("shotgun_pump", "facts.rate"), "rate of fire, with bursts");
    }

    [Test]
    public static void PlansOfMapsShowRoomsWithoutTheirRoofs()
    {
        GameMap map = GameMap.Parse("test", """
            { "spawns": [{ "position": [0, 0, 0], "yaw": 0 }], "boxes": [
              { "center": [0, -0.5, 0], "size": [20, 1, 10], "material": "a" },
              { "center": [5, 3.1, 0], "size": [6, 0.2, 6], "material": "roof" },
              { "center": [-5, 1, 0], "size": [2, 2, 2], "material": "crate" },
              { "center": [-5, 2.5, 3], "size": [2, 5, 1], "material": "wall" } ] }
            """);
        MapPlan plan = MapPlan.Create(map, pixelsPerMeter: 4);
        Check.That(plan is { Width: 80, Height: 40, Left: -10, Top: -5 }, $"{plan.Width} x {plan.Height}");
        Check.That(plan.HeightAt(new Vector3(5, 0, 0)) == 0, "the room below the roof");
        Check.That(plan.HeightAt(new Vector3(-5, 0, 0)) == 2 && plan.HeightAt(new Vector3(-5, 0, 3)) == 5, "massive things show their top");
        Check.That(plan.HeightAt(new Vector3(30, 0, 0)) is null, "outside");
        byte[] picture = plan.Paint();
        int Tone(float x, float z) => picture[((((int)((z + 5) * 4)) * 80) + (int)((x + 10) * 4)) * 4];
        Check.That(Tone(-5, 0) > Tone(5, 0) && Tone(-5.9f, 0) > Tone(-5, 0), "high is lighter, edges are the lightest");
    }

    [Test]
    public static void TheTowerHasAPlanForEveryStorey()
    {
        GameMap map = TestMatch.BaseContent.Maps["base:pegelturm"];
        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        List<MapPlan> plans = map.Floors.Select(floor => MapPlan.Create(map, floor)).ToList();
        int pictures = plans.Select(plan => Convert.ToHexString(plan.Paint())).Distinct().Count();
        double seconds = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds;
        Console.WriteLine($"        {plans.Count} plans of {plans[0].Width} x {plans[0].Height} in {seconds:F2} s");
        Check.That(plans.Count == 7 && pictures == 7 && seconds < 1, $"{pictures} different pictures of {plans.Count} storeys in {seconds:F2} s");
        // The shaft is open down to the bottom.
        Check.That(plans[3].HeightAt(new Vector3(3, 15, 3)) < 6, $"the shaft is at {plans[3].HeightAt(new Vector3(3, 15, 3))}");
        Check.That(map.FloorAt(4.5f) == 5 && map.FloorAt(3) == 0 && map.FloorAt(-2) == 0 && map.FloorAt(28) == 28, "storeys by height");
        Check.That(TestMatch.BaseContent.Maps["base:arena"].FloorAt(3) is null, "other maps have one plan");
    }

    [Test]
    public static void EveryMapHasAUsefulPlan()
    {
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values)
        {
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            MapPlan plan = MapPlan.Create(map);
            byte[] picture = plan.Paint();
            double seconds = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds;
            Check.That(seconds < 1 && plan.Width <= 1024 && plan.Height <= 1024 && picture.Length == plan.Width * plan.Height * 4, $"{map.Id}: {plan.Width} x {plan.Height} in {seconds:F2} s");
            Dictionary<float, MapPlan> storeys = map.Floors.ToDictionary(floor => floor, floor => MapPlan.Create(map, floor));
            foreach (SpawnPoint spawn in map.Spawns)
            {
                plan = map.FloorAt(spawn.Position.Y) is float storey ? storeys[storey] : plan;
                Check.That(plan.HeightAt(spawn.Position) is float height && MathF.Abs(height - spawn.Position.Y) < 0.6f, $"{map.Id}: a player at {spawn.Position} stands on the plan at {plan.HeightAt(spawn.Position)}");
            }
        }
    }
}
