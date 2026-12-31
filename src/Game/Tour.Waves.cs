using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>The pictures of "together against bots": the menus of the mode, the place to hold, a wave, the leader and the end.</summary>
internal sealed partial class Tour
{
    private const byte Attackers = 2;

    private void PlanWaves(Action<string> screenshot)
    {
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        void WaitFor(Func<GameClient, bool> what) => Step(0, () => (m_WaitFor, m_Patience) = (what, 90));

        static List<PlayerSnapshot> Coming(GameClient client) => [.. client.GetRemotePlayers().Where(player => player.Alive && player.Team == Attackers).OrderBy(player => player.PlayerId)];
        static MarkerMessage? Leader(GameClient client) => client.Markers.FirstOrDefault(marker => marker.Label.EndsWith(".boss", StringComparison.Ordinal));

        // In every picture anew, they never stand still.
        void Follow(Func<GameClient, PlayerSnapshot?> who, float distance, float height) => m_Always = () =>
        {
            if (who(main.Session!.Client) is PlayerSnapshot player)
            {
                float yaw = player.Yaw + 0.5f;
                LookAtPlace(player.Position + new Vector3(0, 1.25f, 0), new Vector3(-MathF.Sin(yaw) * distance, height, -MathF.Cos(yaw) * distance));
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

        Step(0.1, () => m_WaitForPhase = "break");
        Step(0.2, main.ShowModeChange);
        Step(0.5, () => screenshot("change-mode"));
        Step(0.1, main.CloseMenu);
        Step(1.5, () => (m_Slot, m_LookAtHill) = (1, true));
        Step(0.2, () => screenshot("break"));
        Step(0.3, () => main.Session!.ShowScore = true);
        Step(0.2, () => screenshot("score"));
        Step(0.1, () => main.Session!.ShowScore = false);
        Step(0.1, () => m_WaitForPhase = "wave");
        Step(0.6, () => (m_LookAtHill, m_AimAtOthers) = (false, true));
        Step(0.2, () => screenshot("wave"));
        WaitFor(client => Coming(client).Count > 0);
        Step(0.5, () => Follow(client => Coming(client).Cast<PlayerSnapshot?>().FirstOrDefault(), 2.6f, 0.4f));
        Step(0.1, () => screenshot("attacker"));
        OwnView();
        Step(0.2, () => screenshot("fight"));
        WaitFor(client => Leader(client) is not null);
        Step(1, () => Follow(client => Leader(client) is MarkerMessage leader ? client.GetRemotePlayers().Where(player => player.PlayerId == leader.Player).Cast<PlayerSnapshot?>().FirstOrDefault() : null, 3.2f, 0.5f));
        Step(0.1, () => screenshot("leader"));
        OwnView();
        Step(0.2, () => screenshot("leader-own"));
        // Either the first try is lost or everything is won, both have a text of their own.
        WaitFor(client => client.Phase is "wave_lost" or "result");
        Step(0.6, () => { });
        Step(0.2, () => screenshot("over"));
        Step(0.1, () => m_WaitForPhase = "result");
        Step(0.5, () => { });
        Step(0.2, () => screenshot("end"));
        // Skips the last kill if it still runs, then the table stands below both lines.
        Step(0.2, () => m_Buttons = InputButtons.Jump);
        Step(0.8, () => m_Buttons = InputButtons.None);
        Step(0.2, () => screenshot("table"));
        // The reason of the result must be gone in the next match.
        Step(0.1, () => m_WaitForPhase = "break");
        Step(1, () => { });
        Step(0.2, () => screenshot("next"));
    }
}
