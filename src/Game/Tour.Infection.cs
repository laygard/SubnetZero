using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>The pictures of "infection": the menus of the mode, the outbreak, the zombies from near, and the own view on both sides.</summary>
internal sealed partial class Tour
{
    private const byte Zombies = 2;

    private void PlanInfection(Action<string> screenshot)
    {
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        void WaitFor(Func<GameClient, bool> what) => Step(0, () => (m_WaitFor, m_Patience) = (what, 60));

        static List<PlayerSnapshot> Undead(GameClient client) => [.. client.GetRemotePlayers().Where(player => player.Alive && player.Team == Zombies).OrderBy(player => player.PlayerId)];

        // In every picture anew, they never stand still.
        void Follow(int which, float turn, float distance, float height) => m_Always = () =>
        {
            if (Undead(main.Session!.Client) is { Count: > 0 } zombies)
            {
                PlayerSnapshot zombie = zombies[which % zombies.Count];
                float yaw = zombie.Yaw + turn;
                LookAtPlace(zombie.Position + new Vector3(0, 1.25f, 0), new Vector3(-MathF.Sin(yaw) * distance, height, -MathF.Cos(yaw) * distance));
            }
        };

        void OwnView() => Step(0.6, () =>
        {
            m_Always = null;
            m_ObjectCamera?.ClearCurrent();
            m_ObjectCamera?.QueueFree();
            m_ObjectCamera = null;
            main.Session!.Hud.Visible = true;
        });

        Step(0.1, () => m_WaitForPhase = "outbreak");
        Step(1.5, () => (m_Slot, m_AimAtOthers) = (1, true));
        Step(0.2, () => screenshot("outbreak"));
        Step(0.1, () => m_WaitForPhase = "live");
        Step(0.6, () => { });
        Step(0.2, () => screenshot("live"));
        WaitFor(client => Undead(client).Count > 0);
        for (int i = 0; i < 4; i++)
        {
            int which = i;
            string name = $"zombie-{i + 1}";
            Step(0.5, () => Follow(which, (which % 2 == 0 ? 0.5f : -0.5f), 1.9f, 0.25f));
            Step(0.1, () => screenshot(name));
        }

        // Without a weapon in the hand nobody survives for long.
        OwnView();
        Step(0.2, () => screenshot("later"));
        WaitFor(client => client.Team == Zombies && client.Alive);
        Step(1.2, () => m_Slot = 3);
        Step(0.2, () => screenshot("own-zombie"));
        Step(0.25, () => m_Buttons = InputButtons.Fire);
        Step(0.1, () => screenshot("own-claws"));
        Step(0.5, () => main.Session!.ShowScore = true);
        Step(0.2, () => screenshot("score"));
        Step(0.1, () => main.Session!.ShowScore = false);
        Step(0.1, () => m_WaitForPhase = "round_end");
        Step(0.5, () => { });
        Step(0.2, () => screenshot("round-end"));
    }
}
