using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Replays of real deaths: bots shoot the player, who then sees it through their eyes.</summary>
internal sealed partial class Tour
{
    private const int KillCamDeaths = 2;

    private Func<bool>? m_WaitUntil;

    private void PlanKillCam(Action<string> screenshot)
    {
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        void Shoot(string name, float progress)
        {
            Step(0, () => m_WaitUntil = () => main.Session!.KillCam is null || main.Session.KillCam.Progress >= progress);
            Step(0, () => screenshot(name));
        }

        Step(0.1, () => m_Slot = 0);
        Step(0, () => m_WaitUntil = () => main.Session!.Client.Alive && main.Session.Client.GetRemotePlayers().Count >= 3);
        // Nobody may die meanwhile, a new life ends every replay.
        Step(1, () => Ask(players => players.ToList().ForEach(player =>
        {
            player.Frozen = true;
            player.SetEffect("tour", new EffectDescription(600, EffectValues.None) { Taken = 0 });
        })));
        // Right at the beginning, when what belongs to the own life has just gone.
        Step(0, () => main.Session!.Client.NextKillClip = Aimed("base:rifle_scoped"));
        Step(0, () => m_WaitUntil = () => main.Session!.KillCam is not null);
        Step(0, () => screenshot("begin"));
        Step(0, () => m_WaitUntil = () => main.Session!.KillCam is null);
        foreach (string weapon in new[] { "base:rifle_scoped", "base:pistol_standard", "base:mg_light" })
        {
            Step(0, () => main.Session!.Client.NextKillClip = Aimed(weapon));
            Step(0, () => m_WaitUntil = () =>
            {
                // A real death from before may have ended it.
                if (main.Session!.KillCam is null && main.Session.Client.NextKillClip is null)
                {
                    main.Session.Client.NextKillClip = Aimed(weapon);
                }

                return main.Session.KillCam is { Progress: > 0.15f, Clip.KillerName: "A" };
            });
            Step(0, () => screenshot($"aimed-{weapon[5..]}"));
        }

        foreach (string weapon in new[] { "base:rifle_allround", "base:sniper_heavy" })
        {
            Step(0, () => main.Session!.Client.NextKillClip = Angled(weapon));
            Step(0, () => m_WaitUntil = () => main.Session!.KillCam is { Clip.KillerName: "C", SecondsAfterKill: > -0.6f });
            Step(0, () => screenshot($"angle-{weapon[5..]}-before"));
            Step(0, () => m_WaitUntil = () => main.Session!.KillCam is { Clip.KillerName: "C", SecondsAfterKill: > 0.3f });
            Step(0, () => screenshot($"angle-{weapon[5..]}-after"));
        }

        Step(0.5, () => main.Session!.Client.NextKillClip = Aimed("base:pistol_standard") with { Views = [Aimed("base:pistol_standard").Views[0]] });
        Step(0.5, () => Ask(players => players.ToList().ForEach(player =>
        {
            player.Frozen = false;
            player.SetEffect("tour", new EffectDescription(0.1, EffectValues.None) { Taken = 0 });
        })));
        for (int i = 1; i <= KillCamDeaths; i++)
        {
            // Without a graphics card a picture takes long, and the replay goes on meanwhile.
            Step(0, () => m_WaitUntil = () => main.Session!.KillCam is { Clip: { Final: false, Seconds: > 4 }, Progress: < 0.4f });
            Shoot($"death-{i}-before", 0.4f);
            Shoot($"death-{i}-hit", 0.87f);
            Step(0.2, () => m_WaitUntil = () => main.Session!.Client.Alive);
        }

        Step(4, () => { });
        Step(0, () =>
        {
            main.Session!.Host!.Ask(server =>
            {
                ((IScriptWorld)server).Finish(0);
                return true;
            });
            m_WaitUntil = () => main.Session!.KillCam is { Clip.Final: true };
        });
        Shoot("final", 0.8f);
        Step(0, () => m_WaitUntil = () => main.Session!.KillCam is null);
        Step(0.5, () => screenshot("after-final"));
    }

    /// <summary>A made up replay in which the killer comes from the side and hits somebody who looks elsewhere, for the line of the shot.</summary>
    private KillClip Angled(string weaponId)
    {
        const int Before = 80, After = 400;
        KillClip clip = Aimed(weaponId);
        KillClipView end = clip.Views[0] with { Pitch = 0, AimShare = 0 };
        Vector3 way = PlayerState.DirectionFromAngles(end.Yaw, 0);
        var side = new Vector3(way.Z, 0, -way.X);
        PlayerSnapshot victim = clip.Players[0].Moments[0]!.Value with { Size = 1, Yaw = end.Yaw + 0.8f, Worn = [], Reloading = false };
        Shot shot = clip.Events[0].Event.Shot with { Yaw = end.Yaw, Pitch = -0.03f };
        return clip with
        {
            KillerName = "C", KillTick = clip.FirstTick + (Before * (uint)clip.Step),
            Views = [.. Enumerable.Range(0, Before + After).Select(i => end with { Position = end.Position + (side * MathF.Max(0, (Before - 8 - i) * 0.05f)) })],
            Players = [new KillClipPlayer(victim.PlayerId, null, [.. Enumerable.Range(0, Before + After).Select(i => (PlayerSnapshot?)(victim with { Alive = i < Before }))])],
            Events = [(clip.FirstTick + (Before * (uint)clip.Step), new GameEvent(1, clip.Killer, shot))],
        };
    }

    /// <summary>
    /// A made up replay in which the killer aims and shoots all the time, at a giant with a flag who is just reloading. None of this is true
    /// at the moment, so it also shows that a replay does not mix with the present.
    /// </summary>
    private KillClip Aimed(string weaponId)
    {
        const int Frames = 1200, Step = 2;
        ulong start = Godot.Time.GetTicksUsec();
        GameClient client = main.Session!.Client;
        List<PlayerSnapshot> others = [.. client.GetRemotePlayers()];
        byte weapon = client.Weapons.NumberOf(weaponId), rifle = client.Weapons.NumberOf("base:rifle_allround");
        Vector3 place = OpenPlace(client.State.Position);
        ShaderWarmUp.MarkWork(ref start, "finding an open place");
        Vector3 way = PlayerState.DirectionFromAngles(0.6f, 0);
        var origin = new Vector3(place.X, place.Y + PlayerState.StandingHeight - PlayerState.EyeBelowTop, place.Z);
        WornMessage[] flag = [new WornMessage(others[1].PlayerId, "flag", "base:assets/props/flag_carried.glb", "team_2", "chest", default)];
        PlayerSnapshot Someone(int i, Vector3 at, float size) => new(others[i].PlayerId, at, 0.6f + MathF.PI, 0, false, true, 0, false, rifle, Reloading: i == 1)
        {
            Size = size, Worn = i == 1 ? flag : [],
        };
        IReadOnlyList<PlayerSnapshot?> Always(PlayerSnapshot moment) => [.. Enumerable.Repeat<PlayerSnapshot?>(moment, Frames)];
        var side = new Vector3(way.Z, 0, -way.X);
        return new KillClip
        {
            Killer = others[0].PlayerId, KillerName = "A", Victim = others[1].PlayerId, VictimName = "B", Weapon = weapon, Final = true,
            TickRate = 64, Step = Step, FirstTick = 1000, KillTick = 1000 + (Frames * Step),
            Views = [.. Enumerable.Repeat(new KillClipView(place, 0.6f, -0.05f, false, true, false, weapon, 1, 0, 0, 20), Frames)],
            Players = [new KillClipPlayer(others[1].PlayerId, null, Always(Someone(1, place + (way * 8), 1.5f))), new KillClipPlayer(others[2].PlayerId, null, Always(Someone(2, place + (way * 8) + (side * 2), 0.5f)))],
            Events = [.. Enumerable.Range(0, Frames / 4).Select(i => ((uint)(1000 + (i * 8)), new GameEvent((uint)i, others[0].PlayerId, new Shot(weapon, origin, 0.5f, 0, 0, (uint)i))))],
        };
    }
}
