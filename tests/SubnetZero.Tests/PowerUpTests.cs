using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>The power-ups and curses of the rule "power_ups", and the effects behind them.</summary>
internal static class PowerUpTests
{
    [Test]
    public static void TheyOnlyFloatAroundIfTheHostWantsThem()
    {
        using TestMatch without = Start(0);
        TestPlayer a = without.Join("A");
        without.Run(3);
        Check.That(a.Client.Entities.Count == 0, "none without the rule");

        using TestMatch match = Start(10);
        TestPlayer b = match.Join("B");
        match.Run(4);
        Check.That(b.Client.Entities.Count >= 8, $"{b.Client.Entities.Count} of 10");
        Check.That(b.Client.Entities.All(entity => entity.Description.Model.StartsWith("base:assets/props/power_", StringComparison.Ordinal)), "each with its model");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void EachOneDoesWhatItsLookPromises()
    {
        using TestMatch match = Start(20);
        TestPlayer player = match.Join("A");
        match.Run(3);
        IScriptPlayer body = ((IScriptWorld)match.Server).Players.Single();
        var seen = new HashSet<Effect>();
        for (int i = 0; i < 60 && seen.Count < EffectTimers.Count; i++)
        {
            if (player.Client.Entities.FirstOrDefault() is not RemoteEntity entity)
            {
                match.Run(2);
                continue;
            }

            Effect effect = EffectTimers.Find(entity.Description.Model["base:assets/props/power_".Length..^4])!.Value;
            foreach (Effect old in Enum.GetValues<Effect>())
            {
                body.SetEffect(old, 0);
            }

            body.Position = entity.Position - new Vector3(0, 0.9f, 0);
            match.Run(0.3);
            Check.That(player.Client.State.Effects.Has(effect) && body.EffectLeft(effect) > 5, $"{effect} is at work, and the client knows it");
            seen.Add(effect);
        }

        Check.That(seen.Count == EffectTimers.Count, $"only {string.Join(", ", seen)}");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void AShotDestroysThem()
    {
        using TestMatch match = Start(12);
        TestPlayer player = match.Join("A");
        match.Run(3);
        IScriptPlayer body = ((IScriptWorld)match.Server).Players.Single();
        GameMap map = player.Client.Map;
        (RemoteEntity target, Vector3 place) = player.Client.Entities.SelectMany(entity => Enumerable.Range(0, 8).Select(i => (Entity: entity, Place: entity.Position + new Vector3(MathF.Cos(i * 0.785f) * 4, -0.94f, MathF.Sin(i * 0.785f) * 4))))
            .First(entry => map.IsFree(PlayerState.BoundsAt(entry.Place, PlayerState.StandingHeight)) && map.IsFreeLine(entry.Place + new Vector3(0, 1.65f, 0), entry.Entity.Position - entry.Place - new Vector3(0, 1.65f, 0)));
        body.Position = place;
        match.Run(0.4);
        Vector3 way = Vector3.Normalize(target.Position - player.Client.State.EyePosition);
        (player.Slot, player.Yaw, player.Pitch) = (1, MathF.Atan2(-way.X, -way.Z), MathF.Asin(way.Y));
        match.Run(0.6);
        player.Buttons = InputButtons.Fire;
        match.RunUntil(() => !player.Client.Entities.Contains(target), 2, "it breaks");
        player.Buttons = InputButtons.None;
        match.Run(0.2);
        bool pieces = false;
        while (player.Client.TryGetMessage(out ServerMessage? message))
        {
            pieces |= message is DebrisMessage;
        }

        Check.That(pieces, "pieces fly");
        Check.That(Enum.GetValues<Effect>().All(effect => body.EffectLeft(effect) == 0), "and nobody gets anything");
    }

    [Test]
    public static void MovementIsPredictedExactly()
    {
        using TestMatch match = Start(0);
        TestPlayer player = match.Join("A");
        match.Run(1);
        IScriptPlayer body = ((IScriptWorld)match.Server).Players.Single();
        Vector3 start = Stand(body);
        body.SetEffect(Effect.Inverted, 1.5);
        body.SetEffect(Effect.Haste, 2);
        match.Run(0.4);
        (player.Yaw, player.Buttons) = (0, InputButtons.Forward);
        match.Run(0.6);
        // Yaw 0 looks along -z, so forward leads to +z now.
        float back = player.Client.State.Position.Z - start.Z;
        float speed = new Vector2(player.Client.State.Velocity.X, player.Client.State.Velocity.Z).Length();
        Check.That(back > 1, $"walks backwards: {back}");
        match.Run(1.3);
        float normal = new Vector2(player.Client.State.Velocity.X, player.Client.State.Velocity.Z).Length();
        Check.Near(speed / normal, EffectTimers.HasteFactor, 0.01f, "faster");
        Check.That(player.Client.State.Velocity.Z < 0, "forward is forward again");
        Check.That(player.Client.LargestCorrection < 0.001f, $"also at the end of both: {player.Client.LargestCorrection}");
    }

    [Test]
    public static void CursedWeaponsShootTheSameOnBothSides()
    {
        using TestMatch match = Start(0);
        TestPlayer player = match.Join("A"), other = match.Join("B");
        player.Client.WantedPrimary = player.Client.Weapons.NumberOf("base:rifle_allround");
        match.Run(1);
        IScriptPlayer body = ((IScriptWorld)match.Server).Players.Single(entry => entry.Id == player.Client.Session.PlayerId);
        Stand(body);
        player.Slot = 1;
        match.Run(0.8);
        int rounds = player.Client.State.Primary.Magazine + player.Client.State.Primary.Reserve;
        body.SetEffect(Effect.OneShot, 4);
        body.SetEffect(Effect.Wild, 4);
        match.Run(0.3);
        Check.That(player.Client.State.Primary.Magazine == 1 && player.Client.State.Primary.Magazine + player.Client.State.Primary.Reserve == rounds, "one round is left in it, and nothing is lost");
        player.Buttons = InputButtons.Fire;
        match.Run(3.5);
        player.Buttons = InputButtons.None;
        match.Run(0.5);
        Check.That(player.Predicted.Count is 1 or 2, $"loads after every shot: {player.Predicted.Count}");
        List<Shot> real = other.Shots.Where(shot => shot.ShooterId == body.Id).Select(shot => shot.Shot).ToList();
        Check.That(real.Count == player.Predicted.Count && real.Zip(player.Predicted).All(pair => MathF.Abs(pair.First.Spread - pair.Second.Spread) < 1e-5f && pair.First.Seed == pair.Second.Seed), "the same shots for everybody");
        Check.That(real[0].Spread > 6 * MathF.PI / 180, $"wild: {real[0].Spread * 180 / MathF.PI} degrees");
    }

    [Test]
    public static void HealthAndArmorAreOnlyLent()
    {
        using TestMatch match = Start(0);
        TestPlayer player = match.Join("A");
        match.Run(1);
        IScriptPlayer body = ((IScriptWorld)match.Server).Players.Single();
        body.Armor = 30;
        body.SetEffect(Effect.Overheal, 2);
        body.SetEffect(Effect.Armor, 2);
        Check.That(body.Health == 150 && body.Armor == 80, $"{body.Health}, {body.Armor}");
        body.SetEffect(Effect.Overheal, 2);
        Check.That(body.Health == 150, "not twice");
        match.Run(1);
        Check.That(player.Client.Health == 150 && player.Client.Own.Armor == 80, "the player sees it");
        match.Run(1.5);
        Check.That(body.Health == 100 && body.Armor == 30, $"back to normal: {body.Health}, {body.Armor}");
        body.SetEffect(Effect.Haste, 60);
        body.SetEffect(Effect.Armor, 60);
        body.Hurt(1000, null);
        match.Run(2.5);
        Check.That(body.Alive && body.Armor == 0 && body.EffectLeft(Effect.Haste) == 0, "everything ends with a life");
    }

    [Test]
    public static void StrengthMakesShotsHurtMore()
    {
        var damage = new List<int>();
        foreach (bool strong in new[] { false, true })
        {
            using TestMatch match = Start(0);
            TestPlayer a = match.Join("A"), b = match.Join("B");
            a.Client.WantedPrimary = a.Client.Weapons.NumberOf("base:rifle_allround");
            match.Run(1);
            IScriptWorld world = match.Server;
            IScriptPlayer shooter = world.Players.Single(entry => entry.Id == a.Client.Session.PlayerId), victim = world.Players.Single(entry => entry.Id == b.Client.Session.PlayerId);
            (shooter.Position, victim.Position) = (new Vector3(-17, 0.001f, 6), new Vector3(-17, 0.001f, 3));
            shooter.SetEffect(Effect.Strength, strong ? 20 : 0);
            a.Slot = 1;
            match.Run(1);
            a.AimAt(victim.Id, 1.1f);
            a.Buttons = InputButtons.Fire;
            match.RunUntil(() => a.Hits.Count > 0, 2, "a hit");
            damage.Add(a.Hits[0].Damage);
        }

        Check.Near(damage[1], damage[0] * EffectTimers.StrengthFactor, 1, "damage");
    }

    [Test]
    public static void BotsFetchTheGoodOnes()
    {
        var log = new List<string>();
        using GameServer server = BotTests.Start(new GameSettings { ModeId = "base:king_of_the_hill", MapId = "base:arena", Bots = 8, PowerUps = 14 }, log);
        IScriptWorld world = server;
        int good = 0, bad = 0;
        var before = new Dictionary<(ushort, Effect), double>();
        BotTests.Run(server, 120, () =>
        {
            foreach (IScriptPlayer bot in world.Players)
            {
                foreach (Effect effect in Enum.GetValues<Effect>())
                {
                    double left = bot.EffectLeft(effect);
                    if (left > before.GetValueOrDefault((bot.Id, effect)))
                    {
                        (good, bad) = EffectTimers.IsCurse(effect) ? (good, bad + 1) : (good + 1, bad);
                    }

                    before[(bot.Id, effect)] = left;
                }
            }
        });
        Console.WriteLine($"        {good} power-ups, {bad} curses in two minutes, {world.Players.Sum(bot => bot.Kills)} kills");
        Check.That(log.Count == 0, string.Join("\n", log.Take(5)));
        Check.That(good >= 8 && good > bad, $"{good} good ones, {bad} curses");
    }

    /// <summary>To a place with room on all sides.</summary>
    private static Vector3 Stand(IScriptPlayer body) => body.Position = new Vector3(-17, 0.001f, 4);

    private static TestMatch Start(int count) => new(TestMatch.Defaults with { ModeId = "base:deathmatch", MapId = count > 0 ? "base:arena" : "base:testhall", PowerUps = count, KillLimit = 0, SpawnProtectionSeconds = 0 });
}
