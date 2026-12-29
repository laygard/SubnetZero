using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>What a shield stops and what not, how it wears out, and what bots make of it.</summary>
internal static class ShieldTests
{
    private const string Shield = "base:shield";

    private static WeaponCatalog Weapons => TestMatch.BaseContent.Weapons;

    private static ShieldInfo Info => Weapons[Weapons.NumberOf(Shield)].Shield!;

    [Test]
    public static void OnlyTheSideOfTheShieldIsCovered()
    {
        Check.That(Hit(1, true, new(0, 0, -3), 1.2f) == HitZone.Shield && Hit(1, true, new(0, 0, -3), 1.65f) == HitZone.Shield, "raised: body and head");
        Check.That(Hit(1, true, new(0, 0, -3), 0.3f) == HitZone.Legs, "the legs are free");
        Check.That(Hit(1, true, new(0, 0, 3), 1.2f) == HitZone.Chest && Hit(1, true, new(3, 0, 0), 1.2f) == HitZone.Chest, "from behind and from the side");
        Check.That(Hit(0, true, new(0, 0, -3), 1.65f) == HitZone.Head && Hit(0, true, new(0, 0, -3), 0.8f) == HitZone.Shield, "lowered: the head is free");
        Check.That(Hit(0, false, new(0, 0, 3), 1.2f) == HitZone.Shield && Hit(0, false, new(0, 0, -3), 1.2f) == HitZone.Chest, "on the back");
        Check.That(Hit(1, true, new(0, 0, -3), 1.1f, crouching: true) == HitZone.Shield && Hit(1, true, new(0, 0, -3), 0.1f, crouching: true) == HitZone.Legs, "crouching: only the feet are free");
        // Somebody behind it is covered as well, somebody inside of the reach of the arms is past it.
        Check.That(Hit(1, true, new(0, 0, -0.35f), 1.2f) == HitZone.Chest, "closer than the plate");
    }

    [Test]
    public static void AShieldStopsBulletsUntilItBreaks()
    {
        using var match = new TestMatch();
        (TestPlayer a, TestPlayer b) = Meet(match);
        b.Buttons = InputButtons.Zoom;
        match.Run(0.5);
        Check.That(b.Client.State.AimShare >= 1 && a.Client.GetRemotePlayers().Single().Shield is { Raised: 1, Damage: 0 }, "everybody sees it raised");
        int blocks = 0;
        match.RunUntil(() =>
        {
            a.Buttons = a.AimAt(b.Client.Session.PlayerId, 1.2f) && match.Server.Tick % 16 < 8 ? InputButtons.Fire : InputButtons.None;
            blocks = b.Hits.Count(hit => hit.Zone == HitZone.Shield);
            return blocks >= 3;
        }, 6, "bullets are stopped");
        Check.That(b.Client.Health == 100 && b.Hits.All(hit => hit.Zone == HitZone.Shield && !hit.Killed), $"unhurt: {b.Client.Health}");
        Check.That(b.Client.State.Primary.Reserve < Info.Health && b.Hits[0].From is float, "it wears out, and the holder knows from where");
        Check.That(a.Client.GetRemotePlayers().Single().Shield is { Damage: > 0 }, "the others see the dents");
        IReadOnlyList<Vector3> ends = a.Client.TraceForDisplay(a.Predicted[^1], a.Client.Session.PlayerId);
        Check.Near(ends[0].X, -17 + Info.Distance, 0.05f, "the picture of the shooter ends at the plate");
        match.RunUntil(() =>
        {
            a.Buttons = a.AimAt(b.Client.Session.PlayerId, 1.2f) && match.Server.Tick % 16 < 8 ? InputButtons.Fire : InputButtons.None;
            return b.Client.State.Primary.IsEmpty;
        }, 30, "it breaks");
        Check.That(b.Client.State.ActiveSlot == 2 && b.Client.Health == 100, "the pistol comes into the hands");
        Check.That(b.Client.LargestCorrection < 0.1f, $"the prediction is the same: {b.Client.LargestCorrection}");
    }

    [Test]
    public static void LegsAndExplosionsStillHurt()
    {
        using var match = new TestMatch(TestMatch.Defaults with { MaxHealth = 1000 });
        (TestPlayer a, TestPlayer b) = Meet(match);
        b.Buttons = InputButtons.Zoom;
        match.Run(0.5);
        match.RunUntil(() =>
        {
            a.Buttons = a.AimAt(b.Client.Session.PlayerId, 0.3f) ? InputButtons.Fire : InputButtons.None;
            return b.Client.Health < 1000;
        }, 5, "a hit below the shield");
        Check.That(b.Hits.Any(hit => hit.Zone == HitZone.Legs), "legs");
        a.Buttons = InputButtons.None;
        match.Run(0.3);
        (int health, int left) = (b.Client.Health, b.Client.State.Primary.Reserve);
        ((IScriptWorld)match.Server).Explode(new Vector3(-15, 0.5f, 0), 6, 200, null);
        match.Run(0.3);
        Check.That(b.Client.Health < health && b.Client.State.Primary.Reserve < left, "the blast hurts both");
    }

    [Test]
    public static void ItIsCarriedTogetherWithAPistolAndMakesSlower()
    {
        PlayerState state = default;
        WeaponHandling.Equip(ref state, Weapons, Weapons.NumberOf("base:rifle_allround"), Weapons.NumberOf("base:pistol_standard"));
        state.ActiveSlot = 2;
        float free = WeaponHandling.SpeedFactor(state, Weapons);
        WeaponHandling.Give(ref state, Weapons, Weapons.NumberOf(Shield));
        Check.That(state.Primary.Reserve == Info.Health && !state.Secondary.IsEmpty, "new shield, and the pistol stays");
        float held = WeaponHandling.SpeedFactor(state, Weapons);
        float raised = WeaponHandling.SpeedFactor(state with { AimShare = 1 }, Weapons);
        float carried = WeaponHandling.SpeedFactor(state with { ActiveSlot = 2 }, Weapons);
        Check.That(raised < held && held < carried && carried < free, $"{raised} {held} {carried} {free}");
        Check.That(!WeaponHandling.WearShield(ref state, Weapons, 100) && WeaponHandling.Take(ref state, 1).Reserve == Info.Health - 100, "whoever picks it up gets the damaged one");

        WeaponHandling.Give(ref state, Weapons, Weapons.NumberOf(Shield));
        var own = new OwnStatus(100, 0, false, 5000, true);
        Weapon weapon = Weapons[Weapons.NumberOf(Shield)];
        Check.That(ShopAdvice.Problem(weapon, Weapons, state, own, []) == "shop.owned", "nothing to repair");
        WeaponHandling.WearShield(ref state, Weapons, 1);
        Check.That(ShopAdvice.Problem(weapon, Weapons, state, own, []) is null, "a damaged one can be replaced");
    }

    [Test]
    public static void WrongValuesAreRefused()
    {
        string file = File.ReadAllText(Path.Combine(TestMatch.ModsFolder, "base", "weapons", "shield.json"));
        string others = string.Join(",", new[] { "pistol_standard", "knife", "rifle_allround" }.Select(name => File.ReadAllText(Path.Combine(TestMatch.ModsFolder, "base", "weapons", $"{name}.json"))));
        WeaponCatalog.Parse($"[{file},{others}]");
        foreach ((string from, string to) in new[] { ("\"slot\": 1", "\"slot\": 2"), ("\"health\": 900", "\"health\": 0"), ("\"width\": 0.56", "\"width\": 9") })
        {
            Check.That(file.Contains(from), $"{from} is not in the file any more");
            try
            {
                WeaponCatalog.Parse($"[{file.Replace(from, to)},{others}]");
            }
            catch (InvalidDataException)
            {
                continue;
            }

            throw new TestFailedException($"accepted: {to}");
        }
    }

    [Test]
    public static void BotsShootAtTheLegsOrWalkAroundIt()
    {
        GameMap map = TestMatch.BaseContent.Maps["base:testhall"];
        var brain = new BotBrain(new NavGrid(map), map, Weapons, BotSkill.Levels[2], 5);
        PlayerState state = default;
        WeaponHandling.Equip(ref state, Weapons, Weapons.NumberOf("base:rifle_allround"), Weapons.NumberOf("base:pistol_standard"));
        state.Position = new Vector3(-10, 0.001f, 0);
        var enemy = new BotEnemy(9, new Vector3(-18, 0.001f, 0), false, Shielded: true);
        BotCommand command = default;
        int shots = 0;
        int sideways = 0;
        for (int i = 0; i < 128; i++)
        {
            command = Think(enemy);
            shots += command.Buttons.HasFlag(InputButtons.Fire) ? 1 : 0;
            sideways += (command.Buttons & (InputButtons.Left | InputButtons.Right)) != 0 ? 1 : 0;
        }

        float aimed = 1.65f + (8 * MathF.Tan(command.Pitch));
        Check.That(shots > 0 && aimed < Info.RaisedTop - Info.Height, $"aims {aimed:0.00} m above the ground");
        Check.That(sideways > 100, "walks around it");
        shots = 0;
        for (int i = 0; i < 64; i++)
        {
            shots += Think(enemy with { Crouching = true }).Buttons.HasFlag(InputButtons.Fire) ? 1 : 0;
        }

        Check.That(shots == 0, "does not waste ammunition");

        // The other side: behind the shield from far away, with the pistol when it is close.
        WeaponHandling.Give(ref state, Weapons, Weapons.NumberOf(Shield));
        BotCommand far = Think(new BotEnemy(10, new Vector3(-10, 0.001f, 30), false));
        Check.That(far.Slot == 1 && far.Buttons.HasFlag(InputButtons.Zoom), "raises it");
        Check.That(Think(new BotEnemy(10, new Vector3(-10, 0.001f, 8), false)).Slot == 2, "shoots with the pistol");

        BotCommand Think(BotEnemy target)
        {
            m_BotTime += 1 / 64.0;
            BotCommand result = brain.Think(new BotView(m_BotTime, state, [target], false));
            (state.Yaw, state.Pitch) = (result.Yaw, result.Pitch);
            return result;
        }
    }

    private static double m_BotTime = 10;

    private static HitZone Hit(float raised, bool inHands, Vector3 from, float height, bool crouching = false)
    {
        // Looks along -z from the middle of an empty place.
        var feet = new Vector3(-10, 0.001f, 0);
        var target = new PlayerPose(2, feet, crouching, default, 0, Info.Cover(inHands, raised, crouching));
        Vector3 origin = feet + from + new Vector3(0, height, 0);
        Vector3 way = Vector3.Normalize(feet + new Vector3(0, height, 0) - origin);
        return HitTest.Trace(TestMatch.BaseContent.Maps["base:testhall"], origin, way, Weapons[Weapons.NumberOf("base:rifle_allround")] with { PenetrationMeters = 0 }, [target]).Zone;
    }

    /// <summary>The second player looks at the first one and has a shield in the hands.</summary>
    private static (TestPlayer A, TestPlayer B) Meet(TestMatch match)
    {
        (TestPlayer a, TestPlayer b) = (match.Join("A"), match.Join("B"));
        IScriptWorld world = match.Server;
        world.Players[0].Position = new Vector3(-10, 0.001f, 0);
        world.Players[1].Position = new Vector3(-17, 0.001f, 0);
        Check.That(world.Players[1].Give(Shield), "the shield exists");
        match.Run(0.4);
        b.AimAt(a.Client.Session.PlayerId, 1.5f);
        match.Run(0.2);
        return (a, b);
    }
}
