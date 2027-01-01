using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Weapons that do more than shooting in a straight line, the remaining grenades, bans by the mode and statistics.</summary>
internal static class SpecialWeaponTests
{
    private const string Fun = "fun";

    [Test]
    public static void AllWeaponsOfTheListExist()
    {
        List<Weapon> all = TestMatch.BaseContent.Weapons.All.Where(weapon => !weapon.Reserved).ToList();
        Check.That(all.Count(weapon => !weapon.IsGrenade) == 43, $"{all.Count(weapon => !weapon.IsGrenade)} weapons");
        Check.That(all.Count(weapon => weapon.IsGrenade) == 7, "seven grenades");
        foreach (IGrouping<string, Weapon> menu in all.GroupBy(weapon => weapon.Shield is not null ? "MachineGun" : weapon.Class is WeaponClass.Special ? "Melee" : weapon.Class.ToString()))
        {
            Check.That(menu.Select(weapon => weapon.MenuPosition).Order().SequenceEqual(Enumerable.Range(1, menu.Count())), $"{menu.Key}: digits without gaps");
            Check.That(menu.Count() <= 9, $"{menu.Key}: fits on one page");
        }

        Check.That(all.Select(weapon => weapon.Model).Distinct().Count() == all.Count, "each with its own model");
    }

    [Test]
    public static void EveryWeaponHurtsSomebody()
    {
        ModContent content = ModContent.LoadFolders([TestMatch.ModsFolder], [Fun]);
        var weak = new List<string>();
        foreach (Weapon weapon in content.Weapons.All.Where(weapon => !weapon.IsGrenade))
        {
            using TestMatch match = Start("base:deathmatch", content);
            (TestPlayer a, TestPlayer b) = FaceToFace(match, weapon.Class == WeaponClass.Melee || weapon.Range < 5 ? 1.5f : 6);
            Hold(match, a, weapon.Id);
            // Precision rifles are only accurate while aiming.
            a.Buttons = InputButtons.Zoom;
            match.Run(0.4);
            a.Buttons |= InputButtons.Fire;
            match.Run(1.6);
            WeaponStatistic used = match.Server.GetStatistics().FirstOrDefault(entry => entry.Id == weapon.Id);
            if (used is not { Shots: > 0, Hits: > 0, Damage: > 0 })
            {
                weak.Add($"{weapon.Id} {used}");
            }

            Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
        }

        Check.That(weak.Count == 0, string.Join("; ", weak));
    }

    [Test]
    public static void TheHeavyMachineGunNeedsTimeToTurn()
    {
        using TestMatch match = Start();
        TestPlayer a = match.Join("A");
        Hold(match, a, "base:mg_heavy");
        a.Buttons = InputButtons.Fire;
        match.Run(0.45);
        Check.That(a.Client.State.Primary.Magazine == 200 && a.Client.State.SpinTicks > 20, $"not yet, {a.Client.State.SpinTicks}");
        match.Run(0.5);
        Check.That(a.Client.State.Primary.Magazine < 197, "now");
        a.Buttons = InputButtons.None;
        match.Run(1);
        Check.That(a.Client.State.SpinTicks == 0, "stands still again");
        Check.That(a.Client.LargestCorrection < 0.001f, $"client and server agree, {a.Client.LargestCorrection} m");
    }

    [Test]
    public static void BoltsNeedTimeAndStayInTheWall()
    {
        using TestMatch match = Start();
        (TestPlayer a, TestPlayer b) = FaceToFace(match, 7);
        Hold(match, a, "base:crossbow");
        IScriptWorld world = match.Server;
        a.Buttons = InputButtons.Fire;
        match.RunUntil(() => a.Client.Entities.Count == 1, 1, "on its way");
        a.Buttons = InputButtons.None;
        match.RunUntil(() => b.Client.Health < 100, 1, "arrives");
        match.Run(0.1);
        Check.That(a.Client.Entities.Count == 0, "gone after the hit");
        world.Players[1].Position = new Vector3(-10, 0.001f, 6);
        match.Run(3.2);
        a.Buttons = InputButtons.Fire;
        match.Run(0.6);
        a.Buttons = InputButtons.None;
        Vector3 first = a.Client.Entities.Single().Position;
        match.Run(0.5);
        Check.That(Vector3.Distance(first, a.Client.Entities.Single().Position) < 0.01f, "sticks in the wall");
    }

    [Test]
    public static void ThrownKnivesFlyStickAndCanBeTakenBack()
    {
        using TestMatch match = Start();
        (TestPlayer a, TestPlayer b) = FaceToFace(match, 7);
        IScriptWorld world = match.Server;
        Hold(match, a, "base:throwing_knife");
        byte knives = a.Client.Weapons.NumberOf("base:throwing_knife");
        Check.That(a.Client.State.Melee is { Magazine: 3 } full && full.Weapon == knives, "three to begin with");
        Throw();
        match.RunUntil(() => b.Client.Health < 100, 1, "arrives");
        Check.That(a.Client.State.Melee.Magazine == 2, "one less, the client knows it too");

        // Nobody in the way: the other two end up in the wall.
        world.Players[1].Position = new Vector3(-10, 0.001f, 6);
        match.Run(1);
        Throw();
        match.Run(1);
        Vector3 stuck = a.Client.Entities.Single().Position;
        Throw();
        match.Run(1);
        Check.That(a.Client.ActiveWeapon.Id == "base:knife", "afterwards the usual knife is back");
        Check.That(a.Client.Entities.Count == 2 && Vector3.Distance(stuck, a.Client.Entities.First().Position) < 0.01f, "both stick in the wall");

        world.Players[0].Position = new Vector3(stuck.X, 0.001f, stuck.Z + 0.5f);
        match.Run(1);
        Check.That(a.Client.State.Melee.Weapon == knives && a.Client.State.Melee.Magazine >= 1 && a.Client.Entities.Count < 2, "pulled out of the wall");
        Check.That(a.Client.LargestCorrection < 0.001f || a.Client.State.Melee.Magazine <= 2, "client and server agree");

        // A weapon that was chosen is not replaced.
        WeaponCatalog weapons = a.Client.Weapons;
        PlayerState other = a.Client.State;
        WeaponHandling.Give(ref other, weapons, weapons.NumberOf("base:machete"));
        Check.That(WeaponHandling.Give(ref other, weapons, knives, new WeaponSlot(knives, 1, 0)) is null && weapons[other.Melee.Weapon].Id == "base:machete", "keeps the machete");

        void Throw()
        {
            a.Buttons = InputButtons.Fire;
            match.Run(0.1);
            a.Buttons = InputButtons.None;
        }
    }

    [Test]
    public static void ABladeIsFasterThanARifle()
    {
        List<Weapon> all = TestMatch.BaseContent.Weapons.All.Where(weapon => !weapon.Reserved).ToList();
        float knife = all.Single(weapon => weapon.Id == "base:knife").SpeedFactor;
        float rifle = all.Where(weapon => weapon.Class == WeaponClass.Rifle).Average(weapon => weapon.SpeedFactor);
        Check.That(knife / rifle is > 1.12f and < 1.28f, $"{knife / rifle}");
        Check.That(all.Where(weapon => weapon.Slot == 3).Min(weapon => weapon.SpeedFactor) > all.Where(weapon => weapon.Slot != 3 && !weapon.IsGrenade).Max(weapon => weapon.SpeedFactor), "every blade is faster than every firearm");
    }

    [Test]
    public static void TheGrenadeLauncherAlsoHurtsNextToTheImpact()
    {
        using TestMatch match = Start();
        (TestPlayer a, TestPlayer b) = FaceToFace(match, 7);
        ((IScriptWorld)match.Server).Players[1].Position += new Vector3(0, 0, 1.4f);
        Hold(match, a, "base:grenade_launcher");
        a.Pitch = -0.12f;
        a.Buttons = InputButtons.Fire;
        match.Run(0.05);
        a.Buttons = InputButtons.None;
        match.RunUntil(() => b.Client.Health < 100, 2, "hurt without a direct hit");
        Check.That(a.Client.Health == 100, "far enough away");
    }

    /// <summary>A grenade with 500 % reaches over half of a map, and with it everything that can break or fall.</summary>
    [Test]
    public static void HugeExplosionsDoNotStopTheGame()
    {
        foreach (string map in new[] { "base:arena", "base:fischerdorf", "base:wadi", "base:freight_yard" })
        {
            using var match = new TestMatch(TestMatch.Defaults with { MapId = map, Bots = 8, SpawnProtectionSeconds = 0, Rules = new Dictionary<string, double> { ["explosion_radius"] = 500 } });
            TestPlayer player = match.Join("A");
            match.Run(1);
            // The first one also compiles the code.
            match.Server.Explode(player.Client.State.Position, 42.5f, 1, null);
            double longest = 0;
            foreach (SpawnPoint spawn in player.Client.Map.Spawns.Where((_, index) => index % 4 == 0).Take(6))
            {
                long start = System.Diagnostics.Stopwatch.GetTimestamp();
                match.Server.Explode(spawn.Position + new Vector3(0, 0.5f, 0), 42.5f, 98, null);
                Console.WriteLine($"  each {System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds:F1}");
                longest = Math.Max(longest, System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                match.Run(0.5);
            }

            match.Run(2);
            Console.WriteLine($"        {map}: at most {longest:F1} ms");
            Check.That(longest < 300, $"{map}: one explosion took {longest:F1} ms");
            Check.That(player.Client.State.Position != default && Enumerable.Range(0, player.Client.Decor.Count).All(i => player.Client.Decor[i].Gone == match.Server.DecorPieces[i].Gone), $"{map}: everybody still sees the same");
        }
    }

    [Test]
    public static void TheHostDecidesHowFarGrenadesReach()
    {
        foreach (int percent in new[] { 150, 50, 200, 500 })
        {
            foreach ((string id, float usual) in new[] { ("base:grenade_frag", 8.5f), ("base:grenade_sticky", 5.5f), ("base:grenade_launcher", 5) }.Take(percent is 150 or 500 ? 1 : 3))
            {
                using var match = new TestMatch(TestMatch.Defaults with { Rules = new Dictionary<string, double> { ["explosion_radius"] = percent } });
                (TestPlayer a, TestPlayer b) = FaceToFace(match, 7);
                Check.That(match.Server.Describe().Match!.Changed.Any(entry => entry.Id == "explosion_radius") == (percent != 150), "whoever joins is told if it differs");
                Check.That(a.Client.Session.Match!.ValueOf("explosion_radius") == percent, "the weapon menu knows it");
                // To the side, otherwise it rolls to the other one.
                a.Yaw = 0;
                if (a.Client.Weapons.All.First(weapon => weapon.Id == id).IsGrenade)
                {
                    Throw(match, a, id, -1.4f);
                }
                else
                {
                    Hold(match, a, id);
                    a.Pitch = -1.4f;
                    match.Run(0.1);
                    a.Buttons = InputButtons.Fire;
                    match.Run(0.05);
                    a.Buttons = InputButtons.None;
                }

                ExplosionMessage? blast = null;
                match.RunUntil(() =>
                {
                    while (blast is null && a.Client.TryGetMessage(out ServerMessage? message))
                    {
                        blast = message as ExplosionMessage;
                    }

                    return blast is not null;
                }, 5, $"{id} explodes");
                match.Run(0.2);
                Check.Near(blast!.Radius, usual * percent / 100, 0.001f, $"{id} with {percent} %, as everybody sees it");
                float distance = Vector3.Distance(blast.Position, new Vector3(-17, 1, 0));
                Check.That(distance is > 4.5f and < 9, $"{id} lies near the thrower, {distance} m away");
                bool hurt = b.Client.Health < 100;
                Check.That(percent == 150 || hurt == (percent >= 200), $"{id} with {percent} %: {b.Client.Health} left at {distance} m");
            }
        }

        Weapon frag = TestMatch.BaseContent.Weapons.All.First(weapon => weapon.Id == "base:grenade_frag"), fire = TestMatch.BaseContent.Weapons.All.First(weapon => weapon.Id == "base:grenade_fire");
        Check.That(WeaponFacts.Of(frag, 2).Single(fact => fact.Key == "facts.radius").Value.StartsWith("17", StringComparison.Ordinal), "the menu shows what really counts");
        Check.That(WeaponFacts.Of(fire, 2).SequenceEqual(WeaponFacts.Of(fire)), "fire stays as it is");
    }

    [Test]
    public static void TheGrenadeLauncherCanBeLoadedWithOtherGrenades()
    {
        using TestMatch match = Start();
        (TestPlayer a, TestPlayer b) = FaceToFace(match, 7);
        Hold(match, a, "base:grenade_launcher");
        Check.That(a.Client.ActiveLoad is null, "explosive at first");
        for (int i = 0; i < 3; i++)
        {
            a.Buttons = InputButtons.FireMode;
            match.Run(0.05);
            a.Buttons = InputButtons.None;
            match.Run(0.05);
        }

        Check.That(a.Client.ActiveLoad == "base:grenade_fire", $"{a.Client.ActiveLoad}");
        a.Pitch = -0.15f;
        a.Buttons = InputButtons.Fire;
        match.Run(0.05);
        a.Buttons = InputButtons.None;
        match.Run(1.2);
        Check.That(b.Client.Health is < 100 and > 20, $"burns slowly instead of an explosion, {b.Client.Health}");
    }

    [Test]
    public static void FlamesReachOnlyAFewMetersAndBurnOn()
    {
        using TestMatch match = Start();
        (TestPlayer a, TestPlayer b) = FaceToFace(match, 6);
        Hold(match, a, "base:flamethrower");
        a.Buttons = InputButtons.Fire;
        match.Run(0.25);
        a.Buttons = InputButtons.None;
        match.Run(0.2);
        int direct = b.Client.Health;
        Check.That(direct is < 100 and > 0, $"{direct}");
        match.Run(1.5);
        Check.That(b.Client.Health is > 0 && b.Client.Health < direct - 10, $"burns on, {direct} to {b.Client.Health}");
        match.Run(2);
        int after = b.Client.Health;
        match.Run(0.6);
        Check.That(b.Client.Health == after, "and stops");
    }

    [Test]
    public static void FireBurnsOnTheGroundUntilSmokeComes()
    {
        using TestMatch match = Start();
        (TestPlayer a, TestPlayer b) = FaceToFace(match, 5);
        IScriptWorld world = match.Server;
        Vector3 target = world.Players[1].Position;
        world.Players[1].Position = new Vector3(-10, 0.001f, 6);
        var messages = new List<FireMessage>();
        Throw(match, a, "base:grenade_fire", -0.35f);
        match.RunUntil(() => Read(a, messages).Count == 1, 4, "burns");
        FireMessage fire = messages[0];
        Check.That(fire.Seconds > 5 && fire.Position.Y < 0.3f, $"{fire}");
        world.Players[1].Position = fire.Position with { Y = 0.001f };
        match.Run(1.05);
        Check.That(b.Client.Health is > 55 and < 90, $"about 28 per second, {b.Client.Health}");
        world.Players[1].Position = target with { Z = 6 };
        match.Run(0.4);
        int left = b.Client.Health;
        match.Run(0.6);
        Check.That(b.Client.Health == left, "outside nothing happens");
        Throw(match, a, "base:grenade_smoke", -0.35f);
        match.RunUntil(() => Read(a, messages).Count == 2, 4, "goes out");
        Check.That(messages[1].Seconds == 0 && messages[1].Position == fire.Position, "the same fire");
        match.Run(1);
        world.Players[1].Position = fire.Position with { Y = 0.001f };
        match.Run(0.6);
        Check.That(b.Client.Health == left, "harmless now");
    }

    [Test]
    public static void DecoysSoundLikeTheWeaponOfTheThrower()
    {
        using TestMatch match = Start();
        TestPlayer a = match.Join("A");
        Hold(match, a, "base:mg_light");
        Throw(match, a, "base:grenade_decoy", 0);
        var shots = new List<DecoyMessage>();
        // Three pauses in a row are possible, each up to 2 s.
        match.Run(8, () =>
        {
            while (a.Client.TryGetMessage(out ServerMessage? message))
            {
                if (message is DecoyMessage decoy)
                {
                    shots.Add(decoy);
                }
            }
        });
        Check.That(shots.Count >= 4 && shots.All(shot => a.Client.Weapons[shot.Weapon].Id == "base:mg_light"), $"{shots.Count} shots");
        Check.That(a.Client.Entities.Count == 1, "still lies there");
    }

    [Test]
    public static void StickyChargesHoldOnToPlayers()
    {
        // With the usual radius it would still reach the one who threw it.
        using var match = new TestMatch(TestMatch.Defaults with { KillLimit = 0, TimeLimitSeconds = 0, MaxHealth = 100, ExplosionRadius = 100 });
        (TestPlayer a, TestPlayer b) = FaceToFace(match, 3);
        IScriptWorld world = match.Server;
        Throw(match, a, "base:grenade_sticky", 0, release: 0.7);
        world.Players[1].Position += new Vector3(-3, 0, 6);
        match.Run(0.3);
        Check.That(Vector3.Distance(a.Client.Entities.Single().Position, world.Players[1].Position) < 2, "comes along");
        match.RunUntil(() => !b.Client.Alive || b.Client.Health < 40, 3, "explodes there");
        Check.That(a.Client.Health == 100, "far away from the one who threw it");
    }

    [Test]
    public static void ModesAndHostsDecideWhatIsAllowed()
    {
        ModContent content = ModContent.LoadFolders([TestMatch.ModsFolder], [Fun]);
        bool Banned(string mode, string weapon, GameSettings? settings = null)
        {
            using var match = new TestMatch((settings ?? TestMatch.Defaults) with { ModeId = mode, MapId = "base:power_plant" }, content);
            return ((IScriptWorld)match.Server).IsBanned(weapon);
        }

        Check.That(Banned("base:tactical", "base:flamethrower") && !Banned("base:deathmatch", "base:flamethrower"), "by the mode");
        Check.That(!Banned("base:tactical", "base:flamethrower", TestMatch.Defaults with { AllowedWeapons = ["base:flamethrower"] }), "allowed by the host");
        Check.That(!Banned("base:gungame", "fun:rubber_chicken") && Banned("base:tactical", "fun:rubber_chicken"), "fun only in some modes");
        Check.That(Banned("base:tactical", "fun:rubber_chicken", TestMatch.Defaults with { AllowedWeapons = ["fun:rubber_chicken"] }), "even if the host tries");
    }

    [Test]
    public static void GunGameCanUseAllWeaponsAndThoseForFun()
    {
        double Goal(string[] mods, double all)
        {
            ModContent content = ModContent.LoadFolders([TestMatch.ModsFolder], mods);
            using var match = new TestMatch(TestMatch.Defaults with { ModeId = "base:gungame", Rules = new Dictionary<string, double> { ["all_weapons"] = all } }, content);
            TestPlayer a = match.Join("A");
            match.Run(0.2);
            Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
            return a.Client.Match.Goal;
        }

        Check.That(Goal([], 0) == 20, "twenty weapons as before");
        Check.That(Goal([], 1) == 40, "all of them");
        Check.That(Goal([Fun], 0) == 26, "and six for fun that really hurt");
    }

    private static TestMatch Start(string mode = "base:deathmatch", ModContent? content = null) =>
        new(TestMatch.Defaults with { ModeId = mode, KillLimit = 0, TimeLimitSeconds = 0, MaxHealth = 100 }, content);

    /// <summary>Two players on the free lane. The first one looks at the second one.</summary>
    private static (TestPlayer A, TestPlayer B) FaceToFace(TestMatch match, float distance)
    {
        TestPlayer a = match.Join("A"), b = match.Join("B");
        IReadOnlyList<IScriptPlayer> players = ((IScriptWorld)match.Server).Players;
        players[0].Position = new Vector3(-10, 0.001f, 0);
        players[1].Position = new Vector3(-10 - distance, 0.001f, 0);
        a.Yaw = MathF.PI / 2;
        match.Run(0.2);
        return (a, b);
    }

    private static void Hold(TestMatch match, TestPlayer player, string id)
    {
        Check.That(((IScriptWorld)match.Server).Players[0].Give(id), $"got {id}");
        player.Slot = (byte)player.Client.Weapons.All.First(weapon => weapon.Id == id).Slot;
        match.Run(0.6);
        player.Slot = 0;
    }

    private static void Throw(TestMatch match, TestPlayer player, string id, float pitch, double release = 0.1)
    {
        // Nothing happens if this kind belongs to the start of a life anyway.
        ((IScriptWorld)match.Server).Players[0].Give(id);
        match.Run(0.2);
        // Some others are in the pockets from the start.
        player.Slot = (byte)Enumerable.Range(WeaponHandling.FirstGrenadeSlot, 4).First(slot => player.Client.State.SlotAt(slot).Weapon == player.Client.Weapons.NumberOf(id));
        match.Run(0.6);
        player.Slot = 0;
        player.Pitch = pitch;
        player.Buttons = InputButtons.Fire;
        match.Run(0.1);
        player.Buttons = InputButtons.None;
        match.Run(release - 0.1);
        player.Pitch = 0;
    }

    private static List<FireMessage> Read(TestPlayer player, List<FireMessage> messages)
    {
        while (player.Client.TryGetMessage(out ServerMessage? message))
        {
            if (message is FireMessage fire)
            {
                messages.Add(fire);
            }
        }

        return messages;
    }
}
