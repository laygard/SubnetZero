using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Replays of deaths: who gets one, what is in it, and what it must never tell.</summary>
internal static class KillCamTests
{
    // Free places in the hall. The wall in the middle is between the first two and the last one.
    private static readonly Vector3 m_Left = new(-17, 0.001f, 0);
    private static readonly Vector3 m_Right = new(-10, 0.001f, 0);

    [Test]
    public static void TheModeDecidesWhatMayBeShown()
    {
        ModContent content = TestMatch.BaseContent;
        foreach (GameModeInfo mode in content.Modes.Values)
        {
            Check.That(!KillCamRules.WhilePlaying(mode, KillCamRules.Off) && !KillCamRules.AtTheEnd(mode, KillCamRules.Off), $"{mode.Id} off");
            // Where all play together against bots, nobody can tell an opponent what the picture shows.
            Check.That(KillCamRules.WhilePlaying(mode, KillCamRules.AsMode) == ((mode.Respawn || mode.BotSettings.Count > 0) && mode.KillCam != KillCamUse.RoundEnd), $"{mode.Id}: only where everybody comes back at once");
        }

        Check.That(KillCamRules.WhilePlaying(content.Modes["base:tactical"], KillCamRules.Always), "the host may allow it for the tactical mode");
        Check.That(!KillCamRules.WhilePlaying(content.Modes["base:ttt"], KillCamRules.Always), "nobody can switch it on where roles are secret");
        Check.That(!KillCamRules.WhilePlaying(content.Modes["base:prop_hunt"], KillCamRules.Always), "nor for hidden players");
        Check.That(!KillCamRules.WhilePlaying(content.Modes["base:deathmatch"] with { Secret = true, KillCam = KillCamUse.Death }, KillCamRules.Always), "not even if a mod says so");
    }

    [Test]
    public static void TheVictimSeesTheShotThroughTheEyesOfTheKiller()
    {
        using TestMatch match = Start(out TestPlayer a, out TestPlayer b);
        a.Yaw = -MathF.PI / 2;
        match.Run(1);
        ushort victim = b.Client.Session.PlayerId;
        match.RunUntil(() =>
        {
            a.AimAt(victim, 1.2f);
            a.Buttons = InputButtons.Fire;
            return !b.Client.Alive;
        }, 5, "a kill");
        a.Buttons = InputButtons.None;
        match.RunUntil(() => b.Client.NextKillClip is not null, 2, "the replay");
        KillClip clip = b.Client.NextKillClip!;
        Check.That(clip.Killer == a.Client.Session.PlayerId && clip.Victim == victim && !clip.Final && clip.KillerName == "A" && clip.VictimName == "B", $"{clip.Killer} {clip.Victim}");
        Check.That(b.Client.Weapons[clip.Weapon].Id == "base:rifle_allround", b.Client.Weapons[clip.Weapon].Id);
        Check.That(clip.Seconds is > 1 and < 3.7f, $"{clip.Seconds} s");
        Check.That(clip.Events.Any(entry => !entry.Event.IsHit && entry.Event.ShooterId == clip.Killer) && clip.Events.Count(entry => entry.Event.Killed) == 1, "the shots and the kill");
        Check.That(clip.Events.All(entry => entry.Event.From is null), "no direction");
        IScriptPlayer killer = ((IScriptWorld)match.Server).Players.First(player => player.Id == clip.Killer);
        Check.That(clip.KillerHealth == killer.Health && Math.Abs(clip.Distance - Vector3.Distance(a.Client.State.Position, clip.Players.Single(player => player.Id == victim).Moments.Last(moment => moment is not null)!.Value.Position)) < 0.3f, $"{clip.KillerHealth} health, {clip.Distance} m");
        Check.That(a.Client.NextKillClip is null, "nobody else gets it");
        PlayerSnapshot stood = clip.Players.Single(player => player.Id == victim).Moments.Last(moment => moment is { Alive: true })!.Value;
        float expected = HitDirection.OnScreen(HitDirection.Bearing(stood.Position, a.Client.State.Position)!.Value, stood.Yaw);
        Check.That(KillShot.Of(clip, b.Client.Weapons) is KillShot { Side: float from } line && Vector3.Distance(line.To, stood.Position + new Vector3(0, 1.2f, 0)) < 0.7f
            && Math.Abs(MathF.IEEERemainder(from - expected, MathF.Tau)) < 0.05f && Math.Abs(line.Rise) < 0.15f, $"the line of the shot, {KillShot.Of(clip, b.Client.Weapons)}");

        var play = new KillClipPlayback(clip, b.Client.Weapons);
        float killAfter = (clip.KillTick - clip.FirstTick) / (float)clip.TickRate;
        play.Advance(killAfter - 0.1f);
        PlayerState view = play.View;
        PlayerSnapshot target = play.Players.Single(player => player.PlayerId == victim);
        Vector3 way = Vector3.Normalize(target.Position + new Vector3(0, 1.2f, 0) - view.EyePosition);
        Check.That(Vector3.Dot(way, PlayerState.DirectionFromAngles(view.Yaw, view.Pitch)) > 0.99f, "looks at the victim");
        Check.That(target.Alive && !play.IsAfterKill && b.Client.Weapons[view.Active.Weapon].Id == "base:rifle_allround", "before the kill");
        play.Advance(0.3f);
        Check.That(play.IsAfterKill && !play.Players.Single(player => player.PlayerId == victim).Alive && !play.IsOver, "after it");
        int events = 0;
        while (play.TryGetEvent(out _))
        {
            events++;
        }

        Check.That(events > 0, "shots arrive in time");
        play.Advance(5);
        Check.That(play.IsOver && play.Progress >= 1 && play.Players.Count > 0, "the last picture stays");
    }

    [Test]
    public static void TheNextLifeWaitsForTheReplayUnlessItIsSkipped()
    {
        double Dead(KillCamWish wish, bool skip)
        {
            using TestMatch match = Start(out _, out TestPlayer b, wish, new() { ["kill_cam_time"] = 1 });
            match.Run(1.6);
            uint started = match.Server.Tick;
            Hurt(match, 0, 1);
            match.RunUntil(() => !b.Client.Alive, 1, "dead");
            if (skip)
            {
                match.RunUntil(() => b.Client.NextKillClip is not null, 2, "the replay");
                b.Client.SkipKillCam();
            }

            match.RunUntil(() => b.Client.Alive, 6, "alive again");
            return (match.Server.Tick - started) / 64.0;
        }

        // 0.5 seconds are the normal time in these tests.
        double none = Dead(KillCamWish.Off, false);
        double full = Dead(KillCamWish.Full, false);
        double skipped = Dead(KillCamWish.Full, true);
        Check.That(none < 0.75, $"without: {none:F2} s");
        Check.That(full is > 2 and < 3.6, $"with: {full:F2} s");
        Check.That(skipped < 1, $"skipped: {skipped:F2} s");
    }

    [Test]
    public static void TheLineOfTheShotOnlyExistsWhereSomethingFlewStraight()
    {
        WeaponCatalog weapons = TestMatch.BaseContent.Weapons;
        // The victim looks to the north (-z), the killer stands behind and to the right, 6 meters above the ground.
        var victim = new PlayerSnapshot(2, default, 0, 0, false, true, 0, false, 0, false);
        var eye = new Vector3(6, 7, 6);
        KillClip Clip(string weapon, uint shotTick, bool withShot = true)
        {
            Vector3 way = Vector3.Normalize(new Vector3(0, PlayerState.StandingHeight * 0.6f, 0) - eye);
            var shot = new Shot(weapons.NumberOf(weapon), eye, MathF.Atan2(-way.X, -way.Z), MathF.Asin(way.Y), weapons[weapons.NumberOf(weapon)].Pellets > 1 ? 0.05f : 0, 7);
            return new KillClip
            {
                Killer = 1, Victim = 2, KillerName = "A", VictimName = "B", Weapon = weapons.NumberOf(weapon), TickRate = 64, Step = 2, FirstTick = 0, KillTick = 96,
                Views = [.. Enumerable.Repeat(new KillClipView(eye, 0, 0, false, true, false, 0, 0, 0, 0, 3), 65)],
                Players = [new KillClipPlayer(2, null, [.. Enumerable.Range(0, 65).Select(i => (PlayerSnapshot?)(victim with { Alive = i < 48 }))])],
                Events = withShot ? [(shotTick, new GameEvent(1, 1, shot)), (96, new GameEvent(2, 1, default, 2, 100, HitZone.Chest, true))] : [],
            };
        }

        foreach (string weapon in new[] { "base:rifle_allround", "base:shotgun_pump", "base:crossbow", "base:throwing_knife" })
        {
            bool flies = weapons[weapons.NumberOf(weapon)].Projectile is not null;
            Check.That(KillShot.Of(Clip(weapon, flies ? 40u : 96u), weapons) is KillShot { Side: float side } shot && Math.Abs(side - (MathF.PI * 0.75f)) < 0.06f
                && shot.Rise is > 0.5f and < 0.8f && shot.To.Length() < 1.8f && shot.From == eye, $"{weapon}: {KillShot.Of(Clip(weapon, flies ? 40u : 96u), weapons)}");
            Check.That(KillShot.Of(Clip(weapon, 96, withShot: false), weapons) is null, $"{weapon}: killed by something else");
        }

        Check.That(KillShot.Of(Clip("base:rifle_allround", 60), weapons) is null, "a shot that missed earlier");
        foreach (Weapon weapon in weapons.All.Where(weapon => weapon.IsGrenade || weapon.Projectile is { Radius: > 0 } || (weapon.Class == WeaponClass.Melee && weapon.Projectile is null)))
        {
            Check.That(KillShot.Of(Clip(weapon.Id, 96), weapons) is null, weapon.Id);
        }

        Check.That(KillShot.Of(Clip("base:rifle_allround", 96) with { Weapon = byte.MaxValue }, weapons) is null, "a script");
    }

    [Test]
    public static void AStutterDoesNotSkipTheShot()
    {
        var clip = new KillClip
        {
            Killer = 1, Victim = 2, KillerName = "A", VictimName = "B", Weapon = 0, TickRate = 64, Step = 2, FirstTick = 0, KillTick = 96,
            Views = [.. Enumerable.Repeat(new KillClipView(default, 0, 0, false, true, false, 0, 0, 0, 0, 3), 65)],
        };
        var play = new KillClipPlayback(clip, TestMatch.BaseContent.Weapons) { Patience = 0.85 };
        double now = 100;
        for (; play.Seconds < 1.2; now += 0.016)
        {
            play.Follow(now);
        }

        // Half a second without a picture, right before the kill after 1.5 seconds.
        now += 0.5;
        play.Follow(now);
        Check.That(!play.IsAfterKill && play.Seconds < 1.35, $"goes on where it was, {play.Seconds:F2} s");
        while (!play.IsOver)
        {
            now += 0.016;
            play.Follow(now);
        }

        Check.That(now - 100 is > 2 and < 2.5, $"and catches up, {now - 100:F2} s instead of 2");
        play = new KillClipPlayback(clip, TestMatch.BaseContent.Weapons);
        play.Follow(0);
        play.Follow(1.5);
        Check.That(play.Seconds is > 1.1f and < 1.2f, $"but never far behind, {play.Seconds:F2} s");
    }

    [Test]
    public static void TheReplayRemembersSizesFlagsAndReloading()
    {
        WornMessage[] flag = [new WornMessage(2, "base:flag", "base:assets/props/flag_carried.glb", "team_1", "chest", new Vector3(0, 0.1f, 0.2f))];
        PlayerSnapshot At(float size, bool carries) => new(2, default, 0, 0, false, true, 2, false, 0, Reloading: carries) { Size = size, Worn = carries ? flag : [] };
        var clip = new KillClip
        {
            Killer = 1, Victim = 2, KillerName = "A", VictimName = "B", Weapon = 0, TickRate = 64, Step = 2, FirstTick = 0, KillTick = 4,
            Views = [.. Enumerable.Repeat(new KillClipView(default, 0, 0, false, true, false, 0, 0, 0, 0, 3), 3)],
            Players = [new KillClipPlayer(2, null, [At(2, true), At(2, true), At(0.45f, false)])],
        };
        IReadOnlyList<PlayerSnapshot?> read = KillClip.Read(clip.Write())!.Players.Single().Moments;
        Check.That(read[0] is { Size: 2, Team: 2, Reloading: true } first && first.Worn.SequenceEqual(flag) && ReferenceEquals(first.Worn, read[1]!.Value.Worn), "with everything that was on the body");
        Check.That(read[2] is { Team: 2, Reloading: false, Worn.Count: 0 } last && Math.Abs(last.Size - 0.45f) < 0.01f, "and without it later");
    }

    [Test]
    public static void TheShortReplayFitsIntoTheNormalWait()
    {
        using TestMatch match = Start(out _, out TestPlayer b, KillCamWish.Short, new() { ["respawn_time"] = 1.5 });
        match.Run(2);
        uint started = match.Server.Tick;
        Hurt(match, 0, 1);
        KillClip? clip = null;
        uint arrived = 0;
        match.RunUntil(() =>
        {
            if (clip is null && b.Client.NextKillClip is not null)
            {
                (clip, arrived) = (b.Client.NextKillClip, match.Server.Tick);
            }

            return clip is not null && b.Client.Alive;
        }, 4, "replay and next life");
        double waited = (match.Server.Tick - started) / 64.0;
        // Up to 0.4 seconds more for a game that falters. All others say earlier that the replay is over.
        Check.That(waited < 2.15, $"{waited:F2} s");
        Check.That(clip!.Seconds is > 0.7f and < 1.2f && ((arrived - started) / 64.0) + clip.Seconds < 1.6, $"{clip.Seconds:F2} s");
    }

    [Test]
    public static void NothingIsSentWhereTheHostDoesNotWantIt()
    {
        using TestMatch match = Start(out _, out TestPlayer b, rules: new() { ["kill_cam"] = 0 });
        match.Run(1);
        Hurt(match, 0, 1);
        match.Run(1.5);
        Check.That(b.Client.Alive && b.Client.NextKillClip is null, "no replay");
    }

    [Test]
    public static void WhoeverTheKillerCouldNotSeeIsLeftOut()
    {
        using TestMatch match = Start(out TestPlayer a, out TestPlayer b);
        TestPlayer hidden = match.Join("Hidden");
        TestPlayer seen = match.Join("Seen");
        IScriptWorld world = match.Server;
        // Behind the wall in the middle, far away from its ends.
        Vector3 eye = new(-10, 1.65f, -9);
        world.Players[0].Position = new Vector3(-10, 0.001f, -9);
        world.Players[1].Position = new Vector3(-12, 0.001f, -9);
        world.Players[2].Position = new Vector3(-3.4f, 0.001f, -9);
        world.Players[3].Position = new Vector3(-13, 0.001f, -7);
        Check.That(world.Raycast(eye, Vector3.UnitX, 6.6f, world.Players[0]).Player is null, "the wall is in between");
        match.Run(1.5);
        hidden.Buttons = InputButtons.Fire;
        match.Run(1.2);
        Hurt(match, 0, 1);
        match.RunUntil(() => b.Client.NextKillClip is not null, 2, "the replay");
        KillClip clip = b.Client.NextKillClip!;
        // The replay may begin before everybody was moved, but the last second is certain.
        uint sure = clip.KillTick - 64;
        ushort id = hidden.Client.Session.PlayerId;
        int from = (int)((sure - clip.FirstTick) / clip.Step);
        Check.That(clip.Players.Where(player => player.Id == id).All(player => player.Moments.Skip(from).All(moment => moment is null)), "somebody behind a wall");
        Check.That(!clip.Events.Any(entry => entry.Tick > sure && entry.Event.ShooterId == id), "not even the shots");
        Check.That(clip.Players.Single(player => player.Id == seen.Client.Session.PlayerId).Moments.Skip(from).Any(moment => moment is not null), "somebody next to the victim");
        Check.That(a.Client.NextKillClip is null, "only for the victim");
    }

    [Test]
    public static void RoundsShowTheLastKillToEverybodyButNothingBefore()
    {
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = "base:tactical", Rules = new Dictionary<string, double> { ["buy_time"] = 1, ["end_time"] = 5 } });
        List<TestPlayer> players = [.. Enumerable.Range(1, 4).Select(i => match.Join($"P{i}", waits: true))];
        players.ForEach(player => player.Client.SendKillCamWish(KillCamWish.Full));
        match.RunUntil(() => players[0].Client.Phase == "live", 12, "a round");
        IScriptWorld world = match.Server;
        List<IScriptPlayer> blue = [.. world.Players.Where(player => player.Team == 1)];
        List<IScriptPlayer> red = [.. world.Players.Where(player => player.Team == 2)];
        match.Run(0.6);
        red[0].Hurt(1000, blue[0]);
        match.Run(1.5);
        Check.That(players.All(player => player.Client.NextKillClip is null), "nothing while the round goes on");
        red[1].Hurt(1000, blue[1]);
        match.RunUntil(() => players.All(player => player.Client.NextKillClip is not null), 3, "everybody sees the last kill");
        Check.That(players.All(player => player.Client.NextKillClip is { Final: true } clip && clip.Killer == blue[1].Id && clip.Victim == red[1].Id), "the right one");
        blue[0].Hurt(1000, null);
        Check.That(blue[0].Alive, "nobody can be hurt meanwhile");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void SecretRolesStaySecretUntilTheRoundIsOver()
    {
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = "base:ttt", Rules = new Dictionary<string, double> { ["prepare_time"] = 3, ["kill_cam"] = 2, ["min_players"] = 4 } });
        List<TestPlayer> players = [.. Enumerable.Range(1, 5).Select(i => match.Join($"P{i}", waits: true))];
        players.ForEach(player => player.Client.SendKillCamWish(KillCamWish.Full));
        match.RunUntil(() => players[0].Client.Phase == "live", 15, "a round");
        match.Run(0.6);
        IScriptWorld world = match.Server;
        // Only the traitor is shown a list of points, the role itself comes as a message for one player.
        for (int i = 0; i < 5 && world.Phase == "live"; i++)
        {
            IScriptPlayer victim = world.Players[i];
            victim.Hurt(1000, world.Players[(i + 1) % 5]);
            if (world.Phase == "live")
            {
                match.Run(1.2);
                Check.That(players.All(player => player.Client.NextKillClip is null), "nobody learns who it was");
            }
        }

        match.RunUntil(() => players.All(player => player.Client.NextKillClip is { Final: true }), 3, "the last kill after the round");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void TheLastKillOfAMatchIsForEverybody()
    {
        using var match = new TestMatch(TestMatch.Defaults with { KillLimit = 1 });
        TestPlayer a = match.Join("A");
        TestPlayer b = match.Join("B");
        TestPlayer c = match.Join("C");
        a.Client.SendKillCamWish(KillCamWish.Full);
        b.Client.SendKillCamWish(KillCamWish.Full);
        match.Run(1);
        Hurt(match, 0, 1);
        match.RunUntil(() => a.Client.NextKillClip is not null && b.Client.NextKillClip is not null, 2, "killer and victim");
        match.Run(0.3);
        Check.That(a.Client.NextKillClip!.Final && b.Client.NextKillClip!.Final && b.Client.Match.Phase == MatchPhase.Result, "the last one");
        Check.That(c.Client.NextKillClip is null, "not for somebody who does not want it");
    }

    [Test]
    public static void DamagedClipsAreRefused()
    {
        using TestMatch match = Start(out _, out TestPlayer b);
        match.Run(1);
        Hurt(match, 0, 1);
        match.RunUntil(() => b.Client.NextKillClip is not null, 2, "the replay");
        byte[] data = b.Client.NextKillClip!.Write();
        Check.That(KillClip.Read(data) is KillClip same && same.Write().SequenceEqual(data), "unchanged after a second trip");
        Check.That(data.Length < 12000, $"{data.Length} bytes");
        var random = new Random(5);
        for (int i = 0; i < 400; i++)
        {
            byte[] broken = [.. data];
            broken[random.Next(broken.Length)] = (byte)random.Next(256);
            _ = KillClip.Read(broken);
            _ = KillClip.Read(data.AsSpan(0, random.Next(data.Length)));
        }
    }

    private static TestMatch Start(out TestPlayer a, out TestPlayer b, KillCamWish wish = KillCamWish.Full, Dictionary<string, double>? rules = null)
    {
        var match = new TestMatch(TestMatch.Defaults with { Rules = rules ?? [] });
        a = match.Join("A");
        b = match.Join("B");
        a.Client.SendKillCamWish(wish);
        b.Client.SendKillCamWish(wish);
        a.Client.WantedPrimary = a.Client.Weapons.NumberOf("base:rifle_allround");
        IScriptWorld world = match.Server;
        world.Players[0].Position = m_Left;
        world.Players[1].Position = m_Right;
        match.Run(0.1);
        return match;
    }

    private static void Hurt(TestMatch match, int killer, int victim)
    {
        IScriptWorld world = match.Server;
        world.Players[victim].Hurt(1000, world.Players[killer]);
    }
}
