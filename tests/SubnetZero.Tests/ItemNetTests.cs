using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Shop, weapons on the ground, grenades and armor with a real server.</summary>
internal static class ItemNetTests
{
    [Test]
    public static void BuyingChecksMoneyAndPossession()
    {
        using TestMatch match = Start();
        TestPlayer a = match.Join("A");
        match.Run(0.2);
        Check.That(a.Client.Own is { Money: 5000, ShopOpen: true, Armor: 0 }, $"{a.Client.Own}");
        Check.That(a.Client.State.Primary.IsEmpty && Holds(a) == "base:pistol_standard", "start weapons");
        a.Client.Buy("base:rifle_allround");
        a.Client.Buy("base:rifle_allround");
        a.Client.Buy("base:vest_helmet");
        a.Client.Buy("base:sniper_heavy");
        a.Client.Buy("base:knife");
        a.Client.Buy("nonsense");
        match.Run(0.3);
        Check.That(a.Client.Own is { Money: 1100, Armor: 100, Helmet: true } && Holds(a) == "base:rifle_allround", $"{a.Client.Own}, {Holds(a)}");
        List<string> notices = Notices(a);
        Check.That(notices.SequenceEqual(["shop.owned", "shop.no_money"]), string.Join(", ", notices));
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void EachSideHasWeaponsOfItsOwn()
    {
        List<Weapon> sided = TestMatch.BaseContent.Weapons.All.Where(weapon => weapon.Side is not null).ToList();
        foreach (string side in new[] { "attackers", "defenders" })
        {
            Check.That(sided.Any(weapon => weapon.Side == side && weapon.Class == WeaponClass.Rifle), $"a rifle for the {side}");
        }

        using var match = new TestMatch(TestMatch.Defaults with { ModeId = "base:tactical", Rules = new Dictionary<string, double> { ["start_money"] = 9000 } });
        TestPlayer a = match.Join("A");
        TestPlayer b = match.Join("B");
        match.Run(0.5);
        Check.That(a.Client.IsAttacker == true && b.Client.IsAttacker == false, $"sides {a.Client.IsAttacker}, {b.Client.IsAttacker}");
        foreach ((string attackers, string defenders) in new[] { ("base:rifle_heavy", "base:rifle_allround"), ("base:rifle_heavy_scoped", "base:rifle_scoped"), ("base:rifle_budget", "base:rifle_budget_b"), ("base:pistol_standard", "base:pistol_silenced"), ("base:smg_cheap", "base:smg_silenced"), ("base:shotgun_sawed", "base:shotgun_semi"), ("base:sniper_auto", "base:sniper_auto_b"), ("base:mg_light", "base:mg_medium"), ("base:grenade_molotov", "base:grenade_fire") })
        {
            Check.That(sided.Any(weapon => weapon.Id == attackers && weapon.Side == "attackers") && sided.Any(weapon => weapon.Id == defenders && weapon.Side == "defenders"), $"{attackers} against {defenders}");
        }

        string Pistol(TestPlayer player) => player.Client.Weapons.All[player.Client.State.Secondary.Weapon].Id;
        Check.That(Pistol(a) == "base:pistol_standard" && Pistol(b) == "base:pistol_silenced", $"everybody starts with the own pistol: {Pistol(a)}, {Pistol(b)}");
        a.Client.Buy("base:rifle_allround");
        b.Client.Buy("base:rifle_heavy");
        match.Run(0.3);
        Check.That(a.Client.State.Primary.IsEmpty && Notices(a).Contains("shop.other_side"), "only for defenders");
        Check.That(b.Client.State.Primary.IsEmpty && Notices(b).Contains("shop.other_side"), "only for attackers");
        a.Client.Buy("base:rifle_heavy");
        b.Client.Buy("base:rifle_allround");
        match.Run(0.3);
        Check.That(Holds(a) == "base:rifle_heavy", Holds(a));
        Check.That(Holds(b) == "base:rifle_allround", Holds(b));
    }

    [Test]
    public static void GrenadesHaveALimitAndAreUsedUp()
    {
        using TestMatch match = Start();
        TestPlayer a = match.Join("A");
        foreach (string id in new[] { "base:grenade_flash", "base:grenade_flash", "base:grenade_flash", "base:grenade_flash", "base:grenade_smoke" })
        {
            a.Client.Buy(id);
        }

        match.Run(0.3);
        Check.That(a.Client.State.Grenade1.Magazine == 3 && a.Client.State.Grenade2.Magazine == 1 && a.Client.Own.Money == 4100, $"{a.Client.State.Grenade1} {a.Client.Own}");
        a.Slot = 5;
        match.Run(0.6);
        Check.That(Holds(a) == "base:grenade_smoke", "in the hands");
        a.Slot = 0;
        a.Buttons = InputButtons.Fire;
        match.Run(0.1);
        a.Buttons = InputButtons.None;
        ServerMessage? smoke = null;
        match.RunUntil(() => (smoke ??= Messages(a).OfType<SmokeMessage>().FirstOrDefault()) is not null, 4, "smoke");
        Check.That(a.Client.State.Grenade2.IsEmpty && Holds(a) == "base:pistol_standard", "the empty hand takes the pistol");
        Check.That(a.Client.Entities.Count == 0, "the grenade is gone");
    }

    [Test]
    public static void ExplosionsHurtByDistanceButNotThroughWalls()
    {
        using TestMatch match = Start();
        TestPlayer a = match.Join("A");
        TestPlayer b = match.Join("B");
        IScriptWorld world = match.Server;
        void Place(int player, Vector3 position) => world.Players[player].Position = position + new Vector3(0, 0.001f, 0);
        Place(0, new Vector3(-10, 0, 0));
        Place(1, new Vector3(-17, 0, 0));
        a.Client.Buy("base:grenade_frag");
        a.Yaw = MathF.PI / 2;
        a.Slot = 4;
        match.Run(0.6);
        a.Slot = 0;
        a.Pitch = -0.1f;
        a.Buttons = InputButtons.Fire | InputButtons.Zoom;
        match.Run(0.1);
        a.Buttons = InputButtons.None;
        match.RunUntil(() => b.Client.Health < 100, 4, "damage");
        Check.That(a.Hits.Any(hit => hit.VictimId == b.Client.Session.PlayerId), "the thrower sees the hit");

        // The wall in the middle of the hall.
        world.Players[1].Health = 100;
        Place(1, new Vector3(-3.4f, 0, -9));
        match.Server.Explode(new Vector3(-4.6f, 0.2f, -9), 8, 200, null);
        Check.That(world.Players[1].Health == 100, "protected by the wall");
        match.Server.Explode(new Vector3(-1, 0.2f, -9), 8, 60, null);
        Check.That(world.Players[1].Health is > 20 and < 90, $"without a wall, {world.Players[1].Health} left");
    }

    [Test]
    public static void FlashesBlindOnlyWhoLooksAtThem()
    {
        using TestMatch match = Start();
        TestPlayer a = match.Join("A");
        TestPlayer b = match.Join("B");
        IScriptWorld world = match.Server;
        world.Players[0].Position = new Vector3(-9, 0.001f, 0);
        world.Players[1].Position = new Vector3(-17, 0.001f, 0);
        a.Yaw = -MathF.PI / 2; // turned away
        b.Yaw = -MathF.PI / 2;
        a.Client.Buy("base:grenade_flash");
        a.Slot = 4;
        match.Run(0.6);
        a.Yaw = MathF.PI / 2;
        a.Slot = 0;
        a.Buttons = InputButtons.Fire | InputButtons.Zoom;
        match.Run(0.05);
        a.Buttons = InputButtons.None;
        a.Yaw = -MathF.PI / 2;
        FlashMessage? own = null;
        FlashMessage? other = null;
        match.RunUntil(() =>
        {
            own ??= Messages(a).OfType<FlashMessage>().FirstOrDefault();
            other ??= Messages(b).OfType<FlashMessage>().FirstOrDefault();
            return own is not null && other is not null;
        }, 4, "flash");
        (float looking, float away) = (other!.Seconds, own!.Seconds);
        Check.That(looking > 2.5f && away < looking / 2, $"looking {looking}, turned away {away}");
    }

    [Test]
    public static void WeaponsCanBeDroppedPickedUpAndAreLostOnDeath()
    {
        using TestMatch match = Start();
        TestPlayer a = match.Join("A");
        TestPlayer b = match.Join("B");
        IScriptWorld world = match.Server;
        world.Players[0].Position = new Vector3(-10, 0.001f, 0);
        world.Players[1].Position = new Vector3(-17, 0.001f, 5);
        a.Yaw = MathF.PI / 2;
        a.Client.Buy("base:rifle_heavy");
        match.Run(0.3);
        a.Buttons = InputButtons.Fire;
        match.Run(0.4);
        a.Buttons = InputButtons.None;
        short left = a.Client.State.Primary.Magazine;
        a.Client.DropWeapon();
        match.RunUntil(() => a.Client.Entities.Count == 1, 1, "on the ground");
        // Objects and inventory come in different packets, one of them can be a moment earlier.
        match.RunUntil(() => a.Client.State.Primary.IsEmpty && Holds(a) == "base:pistol_standard", 1, "gone from the hands");
        match.Run(1.2);
        world.Players[1].Position = a.Client.Entities.Single().Position with { Y = 0.001f };
        match.RunUntil(() => !b.Client.State.Primary.IsEmpty, 1, "picked up by walking over it");
        Check.That(b.Client.State.Primary.Magazine == left && left < 30, "with the ammunition that was left");
        world.Players[1].Hurt(1000, world.Players[0]);
        match.RunUntil(() => a.Client.Entities.Count == 1, 1, "falls down on death");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void ArmorTakesPartOfTheDamage()
    {
        Check.That(Protection.Absorb(40, HitZone.Chest, 0.5f, 100, false) == (20, 10), "half passes");
        Check.That(Protection.Absorb(40, HitZone.Legs, 0.5f, 100, true) == (40, 0), "legs are not covered");
        Check.That(Protection.Absorb(100, HitZone.Head, 0.5f, 100, false) == (100, 0), "no helmet");
        Check.That(Protection.Absorb(100, HitZone.Head, 0.5f, 100, true) == (50, 25), "helmet");
        Check.That(Protection.Absorb(100, HitZone.Chest, 0.5f, 10, false) == (80, 10), "worn out");
    }

    [Test]
    public static void ReturningPlayersGetTheirMoneyBack()
    {
        using TestMatch match = Start();
        TestPlayer a = match.Join("A", key: 77);
        a.Client.Buy("base:vest_helmet");
        match.Run(0.3);
        a.Client.Dispose();
        match.Players.Remove(a);
        match.RunUntil(() => match.Server.PlayerCount == 0, 1, "left");
        TestPlayer again = match.Join("A", key: 77);
        match.Run(0.2);
        Check.That(again.Client.Own.Money == 4000, $"money is restored, {again.Client.Own.Money}");
        TestPlayer stranger = match.Join("B", key: 78);
        match.Run(0.2);
        Check.That(stranger.Client.Own.Money == 5000, "others start normally");
    }

    [Test]
    public static void ATacticalMatchRunsOnARealServerUntilTheEnd()
    {
        GameSettings settings = TestMatch.Defaults with
        {
            ModeId = "base:tactical",
            MapId = "base:power_plant",
            ResultSeconds = 1,
            Rules = new Dictionary<string, double> { ["win_rounds"] = 2, ["half_rounds"] = 1, ["buy_time"] = 1, ["end_time"] = 1 },
        };
        using var match = new TestMatch(settings);
        TestPlayer a = match.Join("A");
        TestPlayer b = match.Join("B");
        IScriptWorld world = match.Server;
        Check.That(a.Client.Team == 1 && b.Client.Team == 2, "one in each team");
        for (int round = 1; round <= 2; round++)
        {
            match.RunUntil(() => a.Client.Phase == "buy", 6, $"round {round} starts");
            match.Run(0.2);
            float start = a.Client.State.Position.Z;
            Check.That(a.Client.State.Frozen && (round == 1 ? start > 20 : start < -20), $"round {round}: starts on its side, {start}");
            a.Buttons = InputButtons.Forward;
            match.Run(0.3);
            a.Buttons = InputButtons.None;
            Check.That(a.Client.State.Position.Z == start, "nobody moves in the buy phase");
            a.Client.Buy("base:grenade_frag");
            match.RunUntil(() => a.Client.Phase == "live" && !a.Client.State.Frozen, 3, "the round goes live");
            Check.That(a.Client.Own.Money == 500, $"start money minus the grenade, {a.Client.Own.Money}");
            world.Players[1].Hurt(1000, world.Players[0]);
            match.RunUntil(() => a.Client.Match.BlueKills == round, 2, "the round is counted");
        }

        match.RunUntil(() => a.Client.Match.Phase == MatchPhase.Result, 3, "end of the match");
        Check.That(a.Client.Match.Winner == 1, "winner");
        match.RunUntil(() => a.Client.Phase == "buy" && a.Client.Match.BlueKills == 0, 8, "the next match starts");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    /// <summary>A mode with everything switched on, but without rounds.</summary>
    private static TestMatch Start()
    {
        using var mods = new TestMods();
        ModContent content = mods.Add(
            "shop",
            ("gamemodes/shop.json", """
                {
                  "id": "shop:shop", "nameKey": "k", "freeWeapons": false, "shop": true, "drops": true,
                  "startWeapons": ["base:pistol_standard"], "script": "gamemodes/shop.lua"
                }
                """),
            ("gamemodes/shop.lua", """
                game.on("PlayerJoin", function(event)
                    if not event.returned then event.player:set_money(5000) end
                end)
                game.on("PlayerSpawn", function(event) event.player:set_shop(true) end)
                """)).Load("shop");
        // Scripts of modes are read when the server starts, so the folder has to exist until then.
        return new TestMatch(TestMatch.Defaults with { ModeId = "shop:shop", RespawnSeconds = 30 }, content);
    }

    private static string Holds(TestPlayer player) => player.Client.Weapons[player.Client.State.Active.Weapon].Id;

    private static List<string> Notices(TestPlayer player) => Messages(player).OfType<NoticeMessage>().Select(message => message.Text).ToList();

    private static List<ServerMessage> Messages(TestPlayer player)
    {
        var messages = new List<ServerMessage>();
        while (player.Client.TryGetMessage(out ServerMessage? message))
        {
            messages.Add(message!);
        }

        return messages;
    }
}
