using System;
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
}
