using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>The replay after a death: who may see it, what it shows and how long it takes.</summary>
internal static class KillCamTests
{
    private const int Rate = 64;

    [Test]
    public static void NobodyLearnsWhatCouldHelpTheLiving()
    {
        bool May(int rule, byte team, bool friends, bool respawn, bool secret = false) => KillCam.MayWatch(rule, team, friends, respawn, secret);
        Check.That(May(KillCam.Fair, 1, friends: true, respawn: true), "with a quick return everybody may");
        Check.That(!May(KillCam.Fair, 1, friends: true, respawn: false), "a friend could be told");
        Check.That(May(KillCam.Fair, 1, friends: false, respawn: false), "the last one of a team");
        Check.That(May(KillCam.Always, 1, friends: true, respawn: false), "the host wants it");
        Check.That(!May(KillCam.Always, 0, friends: false, respawn: false, secret: true), "never with secret roles");
        Check.That(!May(KillCam.Off, 1, friends: false, respawn: true), "switched off");
    }

    [Test]
    public static void AReplayIsShortAndSlowAtTheShot()
    {
        ReplayRecorder recorder = Record(20, _ => true);
        var kill = new KillCamMessage(15 * Rate, 1, 2, 0, 40, 12, false);
        KillReplay replay = KillReplay.Create(recorder, kill)!;
        double seconds = 0;
        bool slow = false;
        var seen = new List<RecordedEvent>();
        while (!replay.IsOver)
        {
            seen.AddRange(replay.Advance(1 / 60.0));
            seconds += 1 / 60.0;
            slow |= replay.Speed < 1;
            PlayerSnapshot killer = replay.Players.Single(player => player.PlayerId == 1);
            Check.Near(killer.Position.X, (float)(replay.Position / Rate), 0.01f, "place of the killer");
        }

        Check.That(seconds is > 4 and < 6, $"{seconds:0.0} s");
        Check.That(slow && seen.Count(item => item.Tick == kill.Tick) == 1, "slow motion and one shot");
        // A hiccup of the computer must not skip the slow part.
        KillReplay jerky = KillReplay.Create(recorder, kill)!;
        int steps = 0;
        for (; !jerky.IsOver; steps++)
        {
            jerky.Advance(0.5);
        }

        Check.Near(steps * 0.5f, (float)seconds, 0.51f, "the same length with a slow computer");
    }

    [Test]
    public static void ADeadKillerHasNoViewAndANewOneAShortOne()
    {
        var kill = new KillCamMessage(15 * Rate, 1, 2, 0, 0, 12, false);
        Check.That(KillReplay.Create(Record(20, tick => tick < 14 * Rate), kill) is null, "died before the grenade went off");
        KillReplay replay = KillReplay.Create(Record(20, tick => tick >= 14 * Rate), kill)!;
        Check.Near((float)replay.Position, 14 * Rate, 2, "begins with the life of the killer");
        Check.That(KillReplay.Create(new ReplayRecorder(Rate), kill) is null, "nothing recorded");
    }

    [Test]
    public static void OnlyTheVictimIsToldAndWatchingDelaysTheReturn()
    {
        using var match = new TestMatch();
        (TestPlayer a, TestPlayer b) = Meet(match);
        KillCamMessage? told = null;
        match.RunUntil(() =>
        {
            a.Buttons = a.AimAt(b.Client.Session.PlayerId, 1.1f) ? InputButtons.Fire : InputButtons.None;
            told ??= Find(b);
            return told is not null && !b.Client.Alive;
        }, 5, "the victim is told");
        a.Buttons = InputButtons.None;
        Check.That(told!.KillerId == a.Client.Session.PlayerId && told.VictimId == b.Client.Session.PlayerId && told is { Health: 100, Final: false }, $"{told}");
        Check.Near(told.Distance, 7, 0.5f, "distance");
        b.Buttons = InputButtons.Watch;
        match.Run(1.5);
        Check.That(!b.Client.Alive, "still watching, although half a second would have been enough");
        Check.That(KillReplay.Create(b.Client.Recorder, told) is KillReplay replay && replay.Players.Count == 2, "own recording");
        b.Buttons = InputButtons.None;
        match.RunUntil(() => b.Client.Alive, 1, "back after skipping");
        Check.That(Find(a) is null, "the killer is not told");
    }

    [Test]
    public static void TheLastKillIsForEverybodyAndTheHostCanSwitchItOff()
    {
        foreach (int rule in new[] { KillCam.Fair, KillCam.Off })
        {
            using var match = new TestMatch(TestMatch.Defaults with { KillLimit = 1, KillCam = rule });
            (TestPlayer a, TestPlayer b) = Meet(match);
            match.RunUntil(() =>
            {
                a.Buttons = a.AimAt(b.Client.Session.PlayerId, 1.1f) ? InputButtons.Fire : InputButtons.None;
                return a.Client.Match.Phase == MatchPhase.Result;
            }, 5, "the match is over");
            match.Run(0.3);
            KillCamMessage? final = Find(a);
            Check.That(rule == KillCam.Off ? final is null : final is { Final: true }, $"rule {rule}: {final}");
        }
    }

    private static (TestPlayer A, TestPlayer B) Meet(TestMatch match)
    {
        (TestPlayer a, TestPlayer b) = (match.Join("A"), match.Join("B"));
        IScriptWorld world = match.Server;
        world.Players[0].Position = new Vector3(-10, 0.001f, 0);
        world.Players[1].Position = new Vector3(-17, 0.001f, 0);
        match.Run(0.4);
        return (a, b);
    }

    private static KillCamMessage? Find(TestPlayer player)
    {
        KillCamMessage? found = null;
        while (player.Client.TryGetMessage(out ServerMessage? message))
        {
            found = message as KillCamMessage ?? found;
        }

        return found;
    }

    /// <summary>Player 1 walks one meter per second along x, player 2 stands still. A shot every second.</summary>
    private static ReplayRecorder Record(int seconds, Func<uint, bool> alive)
    {
        var recorder = new ReplayRecorder(Rate);
        for (uint tick = 2; tick <= seconds * Rate; tick += 2)
        {
            recorder.Add(tick, [new PlayerSnapshot(1, new Vector3(tick / (float)Rate, 0, 0), 0, 0, false, alive(tick), 0, false, 0)]);
            // Large matches come in several packets.
            recorder.Add(tick, [new PlayerSnapshot(2, Vector3.Zero, 0, 0, false, true, 0, false, 0)]);
            if (tick % Rate == 0)
            {
                recorder.Add(new RecordedEvent(tick, new GameEvent(tick, 1, default), null));
            }
        }

        return recorder;
    }
}
