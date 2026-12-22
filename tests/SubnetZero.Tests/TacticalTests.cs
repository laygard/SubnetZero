using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Tests;

/// <summary>Rules and money of the tactical mode. Team 1 attacks first.</summary>
internal static class TacticalTests
{
    private const string Charge = "base:charge";

    [Test]
    public static void AMatchStartsWhenBothTeamsHavePlayers()
    {
        var world = new FakeWorld("base:tactical");
        FakeWorld.FakePlayer a = world.Join("A", 1);
        world.Run(5);
        Check.That(world.Phase == "waiting" && a.Alive && a.ShopOpen && !a.Frozen, "trying things out alone");
        FakeWorld.FakePlayer b = world.Join("B", 2);
        world.RunUntilPhase("buy", 5);
        Check.That(a is { Money: 800, Frozen: true, ShopOpen: true, SpawnGroup: "attack" }, "attacker");
        Check.That(b is { Money: 800, Frozen: true, ShopOpen: true, SpawnGroup: "defend" }, "defender");
        Check.That(a.Items.Contains(Charge) && !b.Items.Contains(Charge), "only attackers get the charge");
        double start = world.Time;
        world.RunUntilPhase("live");
        Check.Near((float)(world.Time - start), 15, 0.1f, "buy phase");
        Check.That(!a.Frozen && a.ShopOpen, "buying is still possible for a while");
        world.Run(20.3);
        Check.That(!a.ShopOpen, "the shop closes after 20 seconds");
        Done(world);
    }

    [Test]
    public static void DefendersWinWhenTimeRunsOutAndMoneyIsPaid()
    {
        (FakeWorld world, FakeWorld.FakePlayer a, FakeWorld.FakePlayer b) = Live();
        double start = world.Time;
        world.RunUntilPhase("round_end");
        Check.Near((float)(world.Time - start), 105, 0.1f, "round time");
        Check.That(world.GetTeamScore(2) == 1 && world.GetTeamScore(1) == 0, "round for the defenders");
        Check.That(a.Money == 800 + 1500 && b.Money == 800 + 3000, $"{a.Money}, {b.Money}");
        world.RunUntilPhase("buy");
        Check.That(a.FreshStarts == b.FreshStarts, "both survived");
        Done(world);
    }

    [Test]
    public static void LossesInARowPayMoreUpToALimit()
    {
        (FakeWorld world, FakeWorld.FakePlayer a, FakeWorld.FakePlayer b) = Live(new() { ["max_money"] = 100000 });
        int[] expected = [1500, 2000, 2500, 3000, 3000];
        foreach (int money in expected)
        {
            int before = a.Money;
            world.RunUntilPhase("round_end");
            Check.That(a.Money - before == money, $"expected {money}, got {a.Money - before}");
            world.RunUntilPhase("live");
        }

        // A win starts the row again.
        world.Kill(b, a);
        world.RunUntilPhase("round_end", 1);
        world.RunUntilPhase("live");
        int last = a.Money;
        world.RunUntilPhase("round_end");
        Check.That(a.Money - last == 1500, "back to the start after a win");
        Done(world);
    }

    [Test]
    public static void KillsPayAndMoneyHasALimit()
    {
        (FakeWorld world, FakeWorld.FakePlayer a, FakeWorld.FakePlayer b) = Live();
        FakeWorld.FakePlayer c = world.Join("C", 2);
        FakeWorld.FakePlayer d = world.Join("D", 1);
        world.RunUntilPhase("buy");
        world.RunUntilPhase("live");
        int before = a.Money;
        world.Kill(b, a);
        Check.That(a.Money == before + 300, "normal kill");
        world.Kill(d, a);
        Check.That(a.Money == before, "a kill in the own team costs the same");
        a.Money = 100;
        d.Alive = true;
        world.Kill(d, a);
        Check.That(a.Money == 0, "never below zero");
        a.Money = 11900;
        world.Kill(c, a, "base:knife");
        Check.That(a.Money == 12000, $"limit, got {a.Money}");
        Done(world);
    }

    [Test]
    public static void PlantedChargeExplodesAndAttackersWin()
    {
        (FakeWorld world, FakeWorld.FakePlayer a, FakeWorld.FakePlayer b) = Live();
        b.Position = new Vector3(100, 0, 0);
        int before = a.Money;
        a.Using = true;
        world.Run(4);
        Check.That(world.Phase == "live", "not outside of a site");
        world.Enter(a, "site_a");
        world.Run(1.5);
        a.Using = false;
        world.Run(0.3);
        a.Using = true;
        world.Run(2);
        Check.That(world.Phase == "live", "an interrupted attempt starts again");
        world.RunUntilPhase("planted", 1.5);
        double start = world.Time;
        Check.That(a.Money == before + 300 && a.Modifiers.Speed == 1, "placed");
        world.Kill(a, b);
        world.Run(1);
        Check.That(world.Phase == "planted", "defenders still have to defuse");
        world.RunUntilPhase("round_end");
        Check.Near((float)(world.Time - start), 40, 0.2f, "time until the explosion");
        Check.That(world.GetTeamScore(1) == 1 && world.Banners.Last().Contains("exploded"), "round for the attackers");
        Done(world);
    }

    [Test]
    public static void DefusingIsFasterWithAKit()
    {
        foreach ((bool kit, float seconds) in new[] { (false, 10f), (true, 5f) })
        {
            (FakeWorld world, FakeWorld.FakePlayer a, FakeWorld.FakePlayer b) = Live();
            Plant(world, a);
            b.Position = new Vector3(5, 0, 0);
            b.Using = true;
            world.Run(1);
            Check.That(b.Modifiers.Speed == 1, "too far away");
            b.Position = new Vector3(1, 0, 0);
            if (kit)
            {
                b.Items.Add("base:defuse_kit");
            }

            double start = world.Time;
            int before = b.Money;
            world.RunUntilPhase("round_end");
            Check.Near((float)(world.Time - start), seconds, 0.3f, "time to defuse");
            Check.That(world.GetTeamScore(2) == 1 && b.Money == before + 300 + 3000, "defenders win and get both rewards");
            Done(world);
        }
    }

    [Test]
    public static void TheChargeFallsDownAndCanBePickedUp()
    {
        (FakeWorld world, FakeWorld.FakePlayer a, FakeWorld.FakePlayer b) = Live(attackers: 2);
        FakeWorld.FakePlayer carrier = world.Players.Cast<FakeWorld.FakePlayer>().Single(player => player.Items.Contains(Charge));
        FakeWorld.FakePlayer mate = world.Players.Cast<FakeWorld.FakePlayer>().Single(player => player.Team == 1 && player != carrier);
        world.Kill(carrier, b);
        FakeWorld.FakeEntity charge = world.Entities.Single();
        carrier.Items.Remove(Charge);
        world.Touch(b, charge);
        Check.That(!b.Items.Contains(Charge) && charge.Exists, "defenders cannot take it");
        world.Touch(mate, charge);
        Check.That(mate.Items.Contains(Charge) && !charge.Exists, "attackers can");
        world.Leave(mate);
        Check.That(world.Entities.Count == 1, "leaving the game drops it as well");
        Done(world);
    }

    [Test]
    public static void OnlyDefendersCanBuyAKit()
    {
        (FakeWorld world, FakeWorld.FakePlayer a, FakeWorld.FakePlayer b) = Live();
        Check.That(!world.MayBuy(a, "base:defuse_kit") && world.MayBuy(b, "base:defuse_kit") && world.MayBuy(a, "base:vest"), "kit");
        Done(world);
    }

    [Test]
    public static void SidesSwitchAndTheFirstToNineWins()
    {
        (FakeWorld world, FakeWorld.FakePlayer a, FakeWorld.FakePlayer b) = Live();
        for (int round = 1; round <= 8; round++)
        {
            world.Kill(b, a);
            world.RunUntilPhase("round_end", 2);
            if (round < 8)
            {
                world.RunUntilPhase("live");
            }
        }

        world.RunUntilPhase("buy");
        Check.That(a is { Money: 800, SpawnGroup: "defend" } && b is { Money: 800, SpawnGroup: "attack" }, "new sides, new start money");
        Check.That(b.Items.Contains(Charge) && !a.Items.Contains(Charge), "the charge changes sides");
        Check.That(world.GetTeamScore(1) == 8, "rounds stay with the team");
        world.RunUntilPhase("live");
        world.Kill(b, a);
        world.RunUntilPhase("result");
        Check.That(world.Winner == 1, "winner");
        world.RunUntilPhase("buy", 30);
        Check.That(world.GetTeamScore(1) == 0 && a is { SpawnGroup: "attack", Money: 800 }, "the next match starts by itself");
        Done(world);
    }

    [Test]
    public static void DeadPlayersStartFreshAndLateOnesWait()
    {
        (FakeWorld world, FakeWorld.FakePlayer a, FakeWorld.FakePlayer b) = Live(attackers: 2);
        FakeWorld.FakePlayer second = world.Players.Cast<FakeWorld.FakePlayer>().Last(player => player.Team == 1);
        FakeWorld.FakePlayer late = world.Join("Late", 2);
        Check.That(!late.Alive && late.Money == 800, "waits for the next round");
        FakeWorld.FakePlayer back = world.Join("Back", 2, returned: true);
        Check.That(back.Money == 0, "money of returning players is restored by the server and not overwritten");
        (int firstBefore, int secondBefore) = (a.FreshStarts, second.FreshStarts);
        world.Kill(second, b);
        world.RunUntilPhase("round_end");
        world.RunUntilPhase("buy");
        Check.That(a.FreshStarts == firstBefore && second.FreshStarts == secondBefore + 1 && late.Alive, "survivors keep their things");
        Done(world);
    }

    [Test]
    public static void AnEmptyTeamEndsTheMatch()
    {
        (FakeWorld world, _, FakeWorld.FakePlayer b) = Live();
        world.Leave(b);
        world.Run(0.5);
        Check.That(world.Phase == "waiting", "back to waiting");
        Done(world);
    }

    private static (FakeWorld World, FakeWorld.FakePlayer A, FakeWorld.FakePlayer B) Live(Dictionary<string, double>? settings = null, int attackers = 1)
    {
        var world = new FakeWorld("base:tactical", settings);
        FakeWorld.FakePlayer a = world.Join("A", 1);
        for (int i = 1; i < attackers; i++)
        {
            world.Join($"A{i + 1}", 1);
        }

        FakeWorld.FakePlayer b = world.Join("B", 2);
        world.RunUntilPhase("live");
        return (world, a, b);
    }

    private static void Plant(FakeWorld world, FakeWorld.FakePlayer player)
    {
        world.Enter(player, "site_b");
        player.Using = true;
        world.RunUntilPhase("planted", 5);
        player.Using = false;
    }

    private static void Done(FakeWorld world) => Check.That(world.Errors.Count == 0, string.Join("\n", world.Errors));
}
