using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>The weapons of the mod "fun" that do something with a script: banana peel, leaf blower, network cable and shrink ray.</summary>
internal static class FunWeaponTests
{
    private static readonly ModContent m_Content = ModContent.LoadFolders([TestMatch.ModsFolder], ["fun"]);

    [Test]
    public static void WhoeverStepsOnABananaPeelSlips()
    {
        using TestMatch match = Start();
        (TestPlayer a, TestPlayer b) = FaceToFace(match, 9);
        IScriptWorld world = match.Server;
        Hold(match, a, "fun:banana_peel");
        a.Pitch = -0.6f;
        Shoot(match, a);
        match.Run(1.2);
        RemoteEntity peel = a.Client.Entities.Single();
        float away = Vector3.Distance(peel.Position, a.Client.State.Position);
        Check.That(a.Client.State.Melee.Magazine == 2 && away is > 1 and < 7 && peel.Position.Y < 0.2f, $"lies on the ground at {peel.Position}, {away} m away");

        world.Players[1].Position = peel.Position + new Vector3(-2, 0.01f, 0);
        b.Yaw = -MathF.PI / 2;
        b.Buttons = InputButtons.Forward;
        Hold(match, b, "base:pistol_standard");
        float fastest = 0;
        match.RunUntil(() => world.Players[1].EffectSecondsLeft("fun:slip") > 0, 1.5, "slips");
        b.Buttons = InputButtons.Fire;
        Vector3 start = world.Players[1].Position;
        int shots = b.Client.State.Secondary.Magazine;
        match.Run(1, () => fastest = MathF.Max(fastest, world.Players[1].Velocity.Length()));
        Check.That(fastest > 5 && Vector3.Distance(start, world.Players[1].Position) > 3, $"slides, {fastest} m/s, {Vector3.Distance(start, world.Players[1].Position)} m");
        Check.That(b.Client.State.Secondary.Magazine == shots, "cannot shoot meanwhile");
        Check.That(b.Client.LargestCorrection < 1, $"{b.Client.LargestCorrection} m");
        match.Run(3);
        Check.That(a.Client.Entities.Count == 0, "the peel is used up");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void OnlySoManyPeelsLieAround()
    {
        using TestMatch match = Start();
        TestPlayer a = match.Join("A");
        IScriptWorld world = match.Server;
        match.Run(0.2);
        world.Players[0].Position = new Vector3(-10, 0.001f, 0);
        a.Yaw = MathF.PI / 2;
        a.Pitch = -0.3f;
        for (int i = 0; i < 2; i++)
        {
            Hold(match, a, "fun:banana_peel");
            for (int k = 0; k < 3; k++)
            {
                Shoot(match, a);
                match.Run(1);
            }
        }

        Check.That(a.Client.Entities.Count == 4, $"{a.Client.Entities.Count} peels");
        Check.That(!a.Client.Weapons[a.Client.State.Melee.Weapon].IsThrown, "the usual knife is back");
    }

    [Test]
    public static void TheLeafBlowerMovesPlayersAndThings()
    {
        using TestMatch match = Start();
        (TestPlayer a, TestPlayer b) = FaceToFace(match, 3);
        IScriptWorld world = match.Server;
        Hold(match, a, "fun:leaf_blower");
        world.DropWeapon("base:rifle_allround", new Vector3(-13.5f, 0.1f, 0.3f));
        match.Run(0.6);
        RemoteEntity weapon = a.Client.Entities.Single();
        Vector3 lay = weapon.Position, stood = world.Players[1].Position;
        a.Pitch = -0.3f;
        a.Buttons = InputButtons.Fire;
        match.Run(0.9);
        a.Buttons = InputButtons.None;
        match.Run(1);
        Vector3 now = a.Client.Entities.Single(entity => entity.Description.Id == weapon.Description.Id).Position;
        Check.That(stood.X - world.Players[1].Position.X > 2.5f, $"player from {stood} to {world.Players[1].Position}");
        Check.That(lay.X - now.X > 1, $"weapon from {lay} to {now}");
        Check.That(b.Client.Health is > 60 and < 100, $"hardly hurts, {b.Client.Health}");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void TheLeafBlowerSendsGrenadesBack()
    {
        float Flies(bool blows)
        {
            using TestMatch match = Start();
            (TestPlayer a, TestPlayer b) = FaceToFace(match, 9);
            IScriptWorld world = match.Server;
            Hold(match, a, "fun:leaf_blower");
            world.Players[1].Give("base:grenade_smoke");
            match.Run(0.2);
            b.Yaw = -MathF.PI / 2;
            b.Slot = (byte)Enumerable.Range(WeaponHandling.FirstGrenadeSlot, 4).First(slot => b.Client.State.SlotAt(slot).Weapon == b.Client.Weapons.NumberOf("base:grenade_smoke"));
            match.Run(0.6);
            Shoot(match, b);
            match.RunUntil(() => a.Client.Entities.Any(entity => entity.Description.Model.Contains("grenade_smoke")), 1, "thrown");
            a.Buttons = blows ? InputButtons.Fire : InputButtons.None;
            match.Run(1);
            return a.Client.Entities.First(entity => entity.Description.Model.Contains("grenade_smoke")).Position.X;
        }

        float with = Flies(true), without = Flies(false);
        Check.That(with < without - 2, $"at {with} instead of {without}");
    }

    [Test]
    public static void TheCablePullsPlayersAndWeapons()
    {
        using TestMatch match = Start();
        (TestPlayer a, TestPlayer b) = FaceToFace(match, 8);
        IScriptWorld world = match.Server;
        Hold(match, a, "fun:cable_whip");
        Shoot(match, a);
        match.Run(0.9);
        float distance = Vector3.Distance(world.Players[0].Position, world.Players[1].Position);
        Check.That(distance < 4 && b.Client.Health < 100, $"{distance} m, health {b.Client.Health}");

        world.Players[1].Position = new Vector3(-10, 0.001f, 8);
        world.DropWeapon("base:rifle_allround", new Vector3(-17, 0.1f, 0));
        match.Run(0.8);
        RemoteEntity weapon = a.Client.Entities.Single();
        Vector3 lay = weapon.Position;
        a.Pitch = -0.2f;
        match.Run(0.1);
        Shoot(match, a);
        match.Run(1.2);
        // It may even have landed in the empty hands.
        RemoteEntity? now = a.Client.Entities.FirstOrDefault(entity => entity.Description.Id == weapon.Description.Id);
        Check.That(now is null || lay.X + 3 < now.Position.X, $"weapon from {lay} to {now?.Position}");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void TheWhipLashesOncePerClickAndPullsWhenItCracks()
    {
        using TestMatch match = Start();
        (TestPlayer a, TestPlayer b) = FaceToFace(match, 7);
        IScriptWorld world = match.Server;
        Hold(match, a, "fun:cable_whip");
        float before = Vector3.Distance(world.Players[0].Position, world.Players[1].Position);
        a.Buttons = InputButtons.Fire;
        match.Run(0.15);
        Check.That(Vector3.Distance(world.Players[0].Position, world.Players[1].Position) > before - 0.1f, "the cable is still on its way");
        match.Run(2.5);
        a.Buttons = InputButtons.None;
        Check.That(Vector3.Distance(world.Players[0].Position, world.Players[1].Position) < 4, "pulled");
        // 18 points, or 27 at the head
        Check.That(b.Client.Health is 82 or 73, $"only one blow while the button is held, health {b.Client.Health}");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void TheOwnTeamIsNotPulledOrBlownAway()
    {
        using TestMatch match = Start("base:team_deathmatch");
        (TestPlayer a, TestPlayer _) = FaceToFace(match, 3);
        IScriptWorld world = match.Server;
        world.Players[1].Team = world.Players[0].Team;
        foreach (string id in new[] { "fun:cable_whip", "fun:leaf_blower" })
        {
            Hold(match, a, id);
            Vector3 before = world.Players[1].Position;
            a.Buttons = InputButtons.Fire;
            match.Run(0.6);
            a.Buttons = InputButtons.None;
            Check.That(Vector3.Distance(before, world.Players[1].Position) < 0.05f, $"{id}: stays");
        }
    }

    [Test]
    public static void TheShrinkRayMakesSmallForAWhile()
    {
        using TestMatch match = Start();
        (TestPlayer a, TestPlayer b) = FaceToFace(match, 5);
        Hold(match, a, "fun:shrink_ray");
        Shoot(match, a);
        match.Run(0.3);
        IScriptWorld world = match.Server;
        Check.That(b.Client.State.Effects.Size is > 0.3f and < 0.4f, $"size {b.Client.State.Effects.Size}");
        Check.That(world.Players[1].EffectSecondsLeft("fun:shrunk") > 9, "for ten seconds");
        match.Run(10);
        Check.That(b.Client.State.Effects.Size == 1, "and back again");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void BotsUseWhatHurtsAndLeaveTheRest()
    {
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = "base:deathmatch", KillLimit = 0, TimeLimitSeconds = 0, Bots = 24, MapId = "base:arena" }, m_Content);
        IScriptWorld world = match.Server;
        var seen = new HashSet<string>();
        match.Run(6, () => seen.UnionWith(world.Players.Select(player => player.Weapon)));
        Check.That(!seen.Contains("fun:leaf_blower") && !seen.Contains("fun:banana_peel"), string.Join(", ", seen));
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    private static TestMatch Start(string mode = "base:deathmatch") =>
        new(TestMatch.Defaults with { ModeId = mode, KillLimit = 0, TimeLimitSeconds = 0, MaxHealth = 100 }, m_Content);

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
        Check.That(((IScriptWorld)match.Server).Players[match.Players.IndexOf(player)].Give(id), $"got {id}");
        player.Slot = (byte)player.Client.Weapons.All.First(weapon => weapon.Id == id).Slot;
        match.Run(0.6);
        player.Slot = 0;
    }

    private static void Shoot(TestMatch match, TestPlayer player)
    {
        player.Buttons = InputButtons.Fire;
        match.Run(0.06);
        player.Buttons = InputButtons.None;
        match.Run(0.05);
    }
}
