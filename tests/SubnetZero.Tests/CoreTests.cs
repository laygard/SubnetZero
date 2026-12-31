using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Tests;

public static class CoreTests
{
    private const float Step = 1f / 64f;

    private static readonly MovementSettings m_Movement = new();

    private static PlayerState Standing => new() { Modifiers = MovementModifiers.None };

    private static GameMap Room(string extraBoxes = "") => GameMap.Parse("room", $$"""
        { "boxes": [ { "center": [0, -0.5, 0], "size": [100, 1, 100], "material": "floor" } {{extraBoxes}} ],
          "spawns": [ { "position": [0, 0, 0], "yaw": 0 } ] }
        """);

    private static PlayerState Walk(GameMap map, PlayerState state, InputButtons buttons, int ticks, MovementSettings? settings = null, float yaw = 0)
    {
        for (int i = 0; i < ticks; i++)
        {
            PlayerMovement.Step(ref state, new PlayerInput((uint)i, buttons, yaw, 0, 0), map, settings ?? m_Movement, Step);
        }

        return state;
    }

    [Test]
    public static void CrouchingInTheAirReachesHigherLedges()
    {
        // A ledge of 1.3 m: too high for a jump, but not with the legs pulled up.
        GameMap map = GameMap.Parse("ledge", """
            { "boxes": [ { "center": [0, -0.5, 0], "size": [20, 1, 20], "material": "a" }, { "center": [0, 0.65, -5], "size": [6, 1.3, 6], "material": "a" } ],
              "spawns": [ { "position": [0, 0, 0], "yaw": 0 } ] }
            """);
        float Climb(bool crouch)
        {
            var state = new PlayerState { Position = new Vector3(0, 0, -0.5f), OnGround = true, Modifiers = MovementModifiers.None };
            for (uint tick = 1; tick < 120; tick++)
            {
                InputButtons buttons = InputButtons.Forward | (tick < 3 ? InputButtons.Jump : 0) | (crouch && tick is > 4 and < 60 ? InputButtons.Crouch : 0);
                PlayerMovement.Step(ref state, new PlayerInput(tick, buttons, 0, 0, tick, 0), map, new MovementSettings(), 1 / 64f);
                Check.That(map.IsFree(state.Bounds), $"stuck at {state.Position}");
            }

            return state.Position.Y;
        }

        Check.That(Climb(false) < 0.1f, $"a normal jump reaches {Climb(false)}");
        Check.Near(Climb(true), 1.3f, 0.02f, "with the legs pulled up");
    }

    [Test]
    public static void LightOfAMapIsCheckedAndOptional()
    {
        static GameMap With(string light) => GameMap.Parse("room", $$"""{ "boxes": [], "spawns": [{ "position": [0, 0, 0], "yaw": 0 }]{{light}} }""");

        Check.That(With("").Light == new MapLight(), "without an entry it is a usual day");
        MapLight evening = With(""", "light": { "sunHeight": 12, "sunColor": "#ff8040" }""").Light;
        Check.Near(evening.SunHeight, 12, 0.001f, "height of the sun");
        Check.Near(evening.Ambient, new MapLight().Ambient, 0.001f, "what is missing stays normal");
        Check.That(With(""", "light": { "lamps": [{ "position": [1, 2, 3], "energy": 0.8 }] }""").Light.Lamps is [{ Energy: 0.8f }], "a lamp");
        Check.That(With(""", "light": { "fires": [{ "position": [1, 2, 3] }] }""").Light.Fires is [{ Radius: 0.3f }], "a fire");
        Check.That(With(""", "light": { "sounds": [{ "file": "base:assets/sounds/lift.ogg", "position": [1, 2, 3] }] }""").Light.Sounds is [{ Range: 18 }], "a sound");
        foreach (string wrong in new[] { "\"haze\": 50", "\"ambient\": 0", "\"sunColor\": \"red\"", "\"sunColor\": null", "\"lamps\": [{ \"position\": [1, 2] }]", "\"fires\": [{ \"position\": [1, 2, 3], \"radius\": 9 }]", "\"sounds\": [{ \"file\": \"a.ogg\", \"position\": [1, 2, 3], \"range\": 900 }]", "\"lamps\": [{ \"position\": [1, 2, 3], \"range\": 90 }]" })
        {
            bool refused = false;
            try
            {
                With($", \"light\": {{ {wrong} }}");
            }
            catch (Exception exception) when (exception is InvalidDataException or System.Text.Json.JsonException)
            {
                refused = true;
            }

            Check.That(refused, $"{wrong} must be refused");
        }
    }

    [Test]
    public static void RunningReachesExactlyRunSpeed()
    {
        PlayerState state = Walk(Room(), Standing, InputButtons.Forward, 64);
        Check.Near(state.Velocity.Z, -m_Movement.RunSpeed, 0.01f, "speed forward");
        PlayerState diagonal = Walk(Room(), Standing, InputButtons.Forward | InputButtons.Right, 64);
        Check.Near(new Vector2(diagonal.Velocity.X, diagonal.Velocity.Z).Length(), m_Movement.RunSpeed, 0.01f, "diagonal speed");
        Check.That(diagonal.Velocity.X > 0, "right must be +X when looking along -Z");
    }

    [Test]
    public static void WallsStopEvenExtremeSpeeds()
    {
        GameMap map = Room(""", { "center": [0, 2, -5], "size": [10, 4, 0.1], "material": "wall" }""");
        var fast = new MovementSettings { RunSpeed = 2000, GroundAcceleration = 1e6f };
        PlayerState state = Walk(map, Standing, InputButtons.Forward, 64, fast);
        Check.That(state.Position.Z > -4.95f + PlayerState.HalfWidth - 0.01f, $"went through the wall to {state.Position.Z}");
    }

    [Test]
    public static void JumpGoesUpAndLands()
    {
        PlayerState state = Walk(Room(), Standing, InputButtons.None, 5);
        Check.That(state.OnGround, "should stand");
        float highest = 0;
        for (int i = 0; i < 80; i++)
        {
            state = Walk(Room(), state, i == 0 ? InputButtons.Jump : InputButtons.None, 1);
            highest = MathF.Max(highest, state.Position.Y);
        }

        Check.That(highest is > 0.9f and < 1.2f, $"jump height {highest}");
        Check.That(state.OnGround, "should have landed");
        Check.Near(state.Position.Y, 0, 0.01f, "height after landing");
    }

    [Test]
    public static void LowPassageNeedsCrouching()
    {
        GameMap map = Room(""", { "center": [0, 2.2, -3], "size": [10, 1.4, 2], "material": "cover" }""");
        Check.That(Walk(map, Standing, InputButtons.Forward, 200).Position.Z > -2, "standing player must be blocked");
        PlayerState below = Walk(map, Standing, InputButtons.Forward | InputButtons.Crouch, 88);
        Check.That(below.Position.Z is < -2 and > -4, $"should be below the obstacle, is at {below.Position.Z}");
        Check.That(Walk(map, below, InputButtons.None, 10).Crouching, "must not stand up inside the obstacle");
        Check.That(!Walk(map, below, InputButtons.Forward, 200).Crouching, "should stand up behind it");
    }

    [Test]
    public static void StairsCanBeWalkedButCratesCannot()
    {
        string stairs = string.Concat(Enumerable.Range(1, 6).Select(i =>
            $$""", { "center": [0, {{(i * 0.125f).ToString(System.Globalization.CultureInfo.InvariantCulture)}}, {{(-2 - (i * 0.4f)).ToString(System.Globalization.CultureInfo.InvariantCulture)}}], "size": [4, {{(i * 0.25f).ToString(System.Globalization.CultureInfo.InvariantCulture)}}, 0.4], "material": "platform" }"""));
        PlayerState top = Walk(Room(stairs), Standing, InputButtons.Forward, 50);
        Check.That(top.Position.Y > 1.4f || top.Position.Z < -4.6f, $"should be up the stairs, is at {top.Position}");
        GameMap crate = Room(""", { "center": [0, 0.45, -3], "size": [4, 0.9, 1], "material": "crate" }""");
        Check.That(Walk(crate, Standing, InputButtons.Forward, 200).Position.Z > -2.2f, "a crate needs a jump");
    }

    [Test]
    public static void HitZonesHaveDifferentDamage()
    {
        GameMap map = Room(""", { "center": [0, 2, -20], "size": [10, 4, 1], "material": "wall" }""");
        Weapon weapon = Rifle with { DamageKeptPer25m = 1, DamageFalloff = null, PenetrationMeters = 0 };
        PlayerPose[] target = [new PlayerPose(7, new Vector3(0, 0, -10), false)];
        TraceResult Shoot(float height, float x = 0) => HitTest.Trace(map, new Vector3(x, height, 0), -Vector3.UnitZ, weapon, target);
        Check.That(Shoot(1.65f) is { Zone: HitZone.Head, PlayerId: 7, Damage: 124 }, $"head {Shoot(1.65f)}");
        Check.That(Shoot(1.2f) is { Zone: HitZone.Chest, Damage: 31 }, "chest");
        Check.That(Shoot(0.8f) is { Zone: HitZone.Stomach, Damage: 38.75f }, "stomach");
        Check.That(Shoot(0.3f) is { Zone: HitZone.Legs, Damage: 23.25f }, "legs");
        Check.That(Shoot(1.65f, 0.25f).Zone == HitZone.None, "beside the head");
        Check.Near(Shoot(1.0f, 2).End.Z, -19.5f, 0.01f, "wall");
    }

    [Test]
    public static void BulletsPassOnlyThinCoverAndLoseDamage()
    {
        PlayerPose[] target = [new PlayerPose(7, new Vector3(0, 0, -10), false)];
        TraceResult Through(string thickness, Weapon weapon) => HitTest.Trace(
            Room($$""", { "center": [0, 2, -5], "size": [10, 4, {{thickness}}], "material": "wall" }"""),
            new Vector3(0, 1.2f, 0), -Vector3.UnitZ, weapon, target);
        float free = HitTest.Trace(Room(), new Vector3(0, 1.2f, 0), -Vector3.UnitZ, Rifle, target).Damage;
        float thin = Through("0.2", Rifle).Damage;
        Check.That(thin > 0 && thin < free * 0.7f, $"thin wall: {thin} of {free}");
        Check.That(Through("0.5", Rifle).PlayerId == 0, "thick wall must stop the bullet");
        Check.That(Through("0.2", m_Weapons[m_Weapons.NumberOf("base:shotgun_pump")]).PlayerId == 0, "pellets must not pass");
        Check.That(HitTest.Trace(Room(), new Vector3(0, 1.2f, 0), -Vector3.UnitZ, Rifle, [new PlayerPose(7, new Vector3(0, 0, -100), false)]).Damage < free * 0.95f, "less damage far away");
    }

    [Test]
    public static void MagazineReloadAndFireRateWork()
    {
        PlayerState state = Armed("base:rifle_allround");
        int shots = Fire(ref state, InputButtons.Fire, 64).Count;
        Check.That(shots is 11 or 10, $"660 rounds per minute are 11 per second, got {shots}");
        shots += Fire(ref state, InputButtons.Fire, 64 * 3).Count;
        Check.That(shots == 30 && state.Primary.Magazine == 0 && state.ReloadTicks > 0, $"empty after 30, got {shots}");
        Fire(ref state, InputButtons.None, 64 * 3);
        Check.That(state.Primary is { Magazine: 30, Reserve: 60 }, $"reloaded, got {state.Primary}");

        state = Armed("base:rifle_allround");
        Fire(ref state, InputButtons.Fire, 30);
        Fire(ref state, InputButtons.Reload, 10);
        Check.That(state.ReloadTicks > 0, "reloading");
        Fire(ref state, InputButtons.None, 5, slot: 2);
        Check.That(state is { ActiveSlot: 2, ReloadTicks: 0 } && state.Primary.Magazine < 30, "switching cancels the reload");
    }

    [Test]
    public static void SemiAutomaticWeaponsNeedAClickPerShot()
    {
        PlayerState state = Armed("base:rifle_allround");
        Fire(ref state, InputButtons.None, 64, slot: 2);
        Check.That(Fire(ref state, InputButtons.Fire, 64).Count == 1, "holding the button fires once");
        int clicks = 0;
        for (int i = 0; i < 4; i++)
        {
            Fire(ref state, InputButtons.None, 15);
            clicks += Fire(ref state, InputButtons.Fire, 1).Count;
        }

        Check.That(clicks == 4, $"four clicks, {clicks} shots");
    }

    [Test]
    public static void RecoilFollowsThePatternAndRecovers()
    {
        PlayerState state = Armed("base:rifle_heavy");
        var shots = Fire(ref state, InputButtons.Fire, 60);
        Check.That(shots[0].Pitch < 0.001f && shots[5].Pitch > 0.05f, "climbs");
        PlayerState again = Armed("base:rifle_heavy");
        Check.That(Fire(ref again, InputButtons.Fire, 60).Select(shot => shot.Pitch).SequenceEqual(shots.Select(shot => shot.Pitch)), "always the same pattern");
        Fire(ref state, InputButtons.None, 128);
        Check.That(state.RecoilShots == 0, "recovers");
    }

    [Test]
    public static void SpreadDependsOnMovementAndIsReproducible()
    {
        Weapon sniper = m_Weapons[m_Weapons.NumberOf("base:sniper_heavy")];
        PlayerState state = Armed("base:sniper_heavy");
        state.OnGround = true;
        float standing = WeaponHandling.SpreadOf(state, sniper, m_Movement);
        state.Zoomed = true;
        float zoomed = WeaponHandling.SpreadOf(state, sniper, m_Movement);
        state.Velocity = new Vector3(5.5f, 0, 0);
        float running = WeaponHandling.SpreadOf(state, sniper, m_Movement);
        state.OnGround = false;
        Check.That(zoomed < standing && standing < running && running < WeaponHandling.SpreadOf(state, sniper, m_Movement), "zoomed < standing < running < air");

        var shot = new Shot(0, Vector3.Zero, 0.3f, 0.1f, 0.05f, 12345);
        Vector3[] first = shot.Directions(500).ToArray();
        Check.That(first.SequenceEqual(shot.Directions(500)), "same seed, same pellets");
        Vector3 center = PlayerState.DirectionFromAngles(0.3f, 0.1f);
        Check.That(first.All(direction => MathF.Acos(MathF.Min(1, Vector3.Dot(direction, center))) < 0.052f), "inside the cone");
        Check.That(first.Count(direction => MathF.Acos(MathF.Min(1, Vector3.Dot(direction, center))) > 0.035f) > 200, "spread over the whole cone");
    }

    private static readonly WeaponCatalog m_Weapons = TestMatch.BaseContent.Weapons;

    private static Weapon Rifle => m_Weapons[m_Weapons.NumberOf("base:rifle_allround")];

    private static PlayerState Armed(string primary)
    {
        PlayerState state = new() { Modifiers = MovementModifiers.None };
        WeaponHandling.Equip(ref state, m_Weapons, m_Weapons.NumberOf(primary), byte.MaxValue);
        return state;
    }

    [Test]
    public static void TacticalReloadLosesTheRestAndTakesLongerWhenEmpty()
    {
        var tactical = new MovementSettings { TacticalReload = 0.12f };
        int Reload(ref PlayerState state, MovementSettings rules)
        {
            Fire(ref state, InputButtons.None, 32, movement: rules);
            Fire(ref state, InputButtons.Reload, 1, movement: rules);
            int ticks = 0;
            for (; state.ReloadTicks > 0; ticks++)
            {
                Fire(ref state, InputButtons.None, 1, movement: rules);
            }

            return ticks;
        }

        PlayerState Left(string id, short magazine, short reserve)
        {
            PlayerState state = Armed(id);
            state.Primary = state.Primary with { Magazine = magazine, Reserve = reserve };
            return state;
        }

        PlayerState usual = Left("base:rifle_allround", 12, 90);
        int normal = Reload(ref usual, m_Movement);
        Check.That(usual.Primary is { Magazine: 30, Reserve: 72 }, $"without the rule nothing is lost, got {usual.Primary}");
        PlayerState used = Left("base:rifle_allround", 12, 90);
        Check.That(Reload(ref used, tactical) == normal && used.Primary is { Magazine: 30, Reserve: 60 }, $"the 12 rounds are lost, got {used.Primary}");
        PlayerState empty = Left("base:rifle_allround", 0, 90);
        // Holding an empty weapon reloads by itself, so the whole time is what counts.
        int longer = WeaponHandling.ReloadTicksOf(Rifle, 0, tactical, 64);
        Fire(ref empty, InputButtons.None, 1, movement: tactical);
        Check.That(empty.ReloadTicks == longer && longer > normal && longer < normal * 1.2f, $"empty takes a little longer: {longer} and {normal}");
        PlayerState last = Left("base:rifle_allround", 12, 10);
        Check.That(Reload(ref last, tactical) == 0 && last.Primary is { Magazine: 12, Reserve: 10 }, $"nobody swaps for fewer rounds, got {last.Primary}");
        PlayerState shells = Left("base:shotgun_pump", 3, 20);
        int total = shells.Primary.Magazine + shells.Primary.Reserve;
        Reload(ref shells, tactical);
        Check.That(shells.Primary.Magazine + shells.Primary.Reserve == total && shells.Primary.Magazine > 3, $"single shells are never lost, got {shells.Primary}");
        Check.That(!new GameSettings().TacticalReload && CommonRules.Apply(new GameSettings(), new System.Collections.Generic.Dictionary<string, double> { ["tactical_reload"] = 1 }).TacticalReload, "a rule that is off at first");
    }

    private static System.Collections.Generic.List<Shot> Fire(ref PlayerState state, InputButtons buttons, int ticks, byte slot = 0, MovementSettings? movement = null)
    {
        var shots = new System.Collections.Generic.List<Shot>();
        for (int i = 0; i < ticks; i++)
        {
            if (WeaponHandling.Step(ref state, new PlayerInput((uint)i, buttons, 0, 0, 0, slot), m_Weapons, movement ?? m_Movement, 64) is Shot shot)
            {
                shots.Add(shot);
            }
        }

        return shots;
    }

    [Test]
    public static void BurstsFireByThemselvesAndPauseAfterwards()
    {
        PlayerState state = Armed("base:rifle_burst");
        Weapon weapon = m_Weapons[state.Primary.Weapon];
        // Even a very short click fires the whole burst.
        List<Shot> shots = [.. Fire(ref state, InputButtons.Fire, 1), .. Fire(ref state, InputButtons.None, 40)];
        Check.That(shots.Count == 3 && state.Primary.Magazine == weapon.Magazine - 3, $"{shots.Count} shots");
        Check.That(shots[2].Pitch > shots[0].Pitch, "the recoil adds up inside the burst");

        // Holding the trigger does not start another one, repeated clicks are limited by the pause.
        state = Armed("base:rifle_burst");
        Check.That(Fire(ref state, InputButtons.Fire, 120).Count == 3, "one burst for each pull");
        state = Armed("base:rifle_burst");
        int count = 0;
        for (int i = 0; i < 64; i++)
        {
            count += Fire(ref state, i % 2 == 0 ? InputButtons.Fire : InputButtons.None, 1).Count;
        }

        int cycle = (2 * weapon.BurstIntervalTicks(64)) + weapon.FireIntervalTicks(64);
        Check.That(Math.Abs(count - (3 * 64f / cycle)) <= 3, $"{count} shots in a second");
    }

    [Test]
    public static void BurstsEndWithTheMagazineAndWithAnotherWeapon()
    {
        PlayerState state = Armed("base:rifle_burst");
        state.Primary = state.Primary with { Magazine = 2, Reserve = 0 };
        Check.That(Fire(ref state, InputButtons.Fire, 60).Count == 2 && state.BurstLeft == 0, "only what is in the magazine");
        state = Armed("base:rifle_burst");
        Check.That(Fire(ref state, InputButtons.Fire, 1).Count == 1, "first shot");
        Check.That(Fire(ref state, InputButtons.None, 60, 2).Count == 0 && state.ActiveSlot == 2, "the burst does not go on with the pistol");
    }

    [Test]
    public static void AllWeaponsAreCompleteAndHaveTheirOwnDigit()
    {
        List<Weapon> weapons = m_Weapons.All.Where(weapon => !weapon.IsGrenade && !weapon.Reserved && weapon.Id.StartsWith("base:", StringComparison.Ordinal)).ToList();
        Check.That(weapons.Count == 43, $"{weapons.Count} weapons");
        Check.That(weapons.GroupBy(weapon => (weapon.Shield is null ? weapon.Class : WeaponClass.MachineGun, weapon.MenuPosition)).All(group => group.Count() == 1), "every digit is used once");
        Check.That(weapons.Count(weapon => weapon is { Slot: 3, Default: true }) == 1, "one weapon for close combat is always there");
        foreach (Weapon weapon in weapons)
        {
            Check.That(System.IO.File.Exists(TestMatch.BaseContent.Locate(weapon.Model!)), $"{weapon.Id}: model");
        }
    }

    [Test]
    public static void AllMapsHaveFreeSpawnsFor32()
    {
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values)
        {
            CheckSpawns(map);
        }
    }

    /// <summary>Walks over the map with a grid of half meters, including steps.</summary>
    [Test]
    public static void BothTeamsReachBothTargetsOfTheTacticalMap()
    {
        GameMap map = TestMatch.BaseContent.Maps["base:power_plant"];
        foreach (string group in new[] { "attack", "defend" })
        {
            List<SpawnPoint> spawns = map.Spawns.Where(spawn => spawn.Group == group).ToList();
            Check.That(spawns.Count >= 16, $"{group}: enough spawns for a full team");
            MapZone shop = map.Zones.Single(zone => zone.Name == $"buy_{group}");
            Check.That(spawns.All(spawn => shop.Bounds.Overlaps(PlayerState.BoundsAt(spawn.Position, 1.8f))), $"{group}: all start in the shop");
            Dictionary<(int, int), float> reached = Explore(map, spawns[0].Position);
            foreach (string target in new[] { "site_a", "site_b" })
            {
                MapZone zone = map.Zones.Single(zone => zone.Name == target);
                int places = reached.Count(cell => zone.Bounds.Overlaps(PlayerState.BoundsAt(new Vector3(cell.Key.Item1 * 0.5f, cell.Value, cell.Key.Item2 * 0.5f), 1.8f)));
                Check.That(places > 60, $"{group} reaches {target}: {places} places");
            }
        }
    }

    private static Dictionary<(int, int), float> Explore(GameMap map, Vector3 start)
    {
        var reached = new Dictionary<(int, int), float>();
        var open = new Queue<(int X, int Z)>();
        (int X, int Z) first = ((int)MathF.Round(start.X * 2), (int)MathF.Round(start.Z * 2));
        reached[first] = 0;
        open.Enqueue(first);
        while (open.TryDequeue(out (int X, int Z) cell))
        {
            foreach ((int dx, int dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                (int X, int Z) next = (cell.X + dx, cell.Z + dz);
                if (reached.ContainsKey(next))
                {
                    continue;
                }

                for (int step = 2; step >= -8; step--)
                {
                    // Up two steps of 25 cm at once, because a cell is wider than a step. Down as far as wanted.
                    float height = MathF.Max(0, reached[cell] + (step * 0.25f));
                    if (map.IsFree(PlayerState.BoundsAt(new Vector3(next.X * 0.5f, height + 0.01f, next.Z * 0.5f), 1.8f))
                        && (height == 0 || !map.IsFree(PlayerState.BoundsAt(new Vector3(next.X * 0.5f, height - 0.1f, next.Z * 0.5f), 0.2f))))
                    {
                        reached[next] = height;
                        open.Enqueue(next);
                        break;
                    }
                }
            }
        }

        return reached;
    }

    private static void CheckSpawns(GameMap map)
    {
        Check.That(map.Spawns.Count >= 32, "at least 32 spawns");
        foreach (SpawnPoint spawn in map.Spawns)
        {
            Aabb bounds = PlayerState.BoundsAt(spawn.Position, PlayerState.StandingHeight);
            Check.That(map.IsFree(bounds), $"{map.Id}: spawn {spawn.Position} is inside a box");
            Check.That(map.Spawns.Count(other => bounds.Overlaps(PlayerState.BoundsAt(other.Position, 1.8f))) == 1, $"{map.Id}: spawn {spawn.Position} overlaps another");
            Vector3 look = PlayerState.DirectionFromAngles(spawn.Yaw, 0);
            Check.That(Vector3.Dot(look, -spawn.Position) > 0, $"{map.Id}: spawn {spawn.Position} looks at the wall");
        }
    }

    [Test]
    public static void NamesAreCleaned()
    {
        Check.That(TextRules.Clean("  Do\nmi\u202E ", 24) == "Domi", "control and direction characters");
        Check.That(TextRules.Clean(new string('x', 100), 24).Length == 24, "length");
        Check.That(TextRules.Clean("\n\t ", 24) == "", "only invisible characters");
    }
}
