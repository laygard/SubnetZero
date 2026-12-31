using System;
using System.Linq;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>The pictures of the tournament: the menus of the mode, the tree, a duel, watching the others and the winner.</summary>
internal sealed partial class Tour
{
    private void PlanDuel(Action<string> screenshot)
    {
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        void WaitFor(Func<GameClient, bool> what) => Step(0, () => (m_WaitFor, m_Patience) = (what, 300));

        static BracketDuel? Live(GameClient client) => client.Bracket?.Duels.FirstOrDefault(duel => duel.Live);

        Step(0.1, () => m_WaitForPhase = "duel_tree");
        Step(1, () => { });
        Step(0.2, () => screenshot("tree"));
        // Which of them comes first is drawn.
        WaitFor(client => client.Phase == "duel_ready" && client.Alive);
        Step(1.5, () => m_AimAtOthers = true);
        Step(0.2, () => screenshot("ready"));
        Step(0.1, () => m_WaitForPhase = "duel");
        Step(1.5, () => { });
        Step(0.2, () => screenshot("duel"));
        // Nobody defends this player, so somebody else goes on.
        WaitFor(client => !client.Alive && client.Phase == "duel_over");
        Step(0.3, () => screenshot("over"));
        WaitFor(client => !client.Alive && client.Phase == "duel" && Live(client) is not null);
        Step(2.5, () => { });
        Step(0.2, () => screenshot("watch"));
        Step(0.5, () => main.Session!.ShowScore = true);
        Step(0.2, () => screenshot("watch-tree"));
        Step(0.1, () => main.Session!.ShowScore = false);
        Step(0.1, () => m_WaitForPhase = "duel_champion");
        Step(1, () => { });
        Step(0.2, () => screenshot("champion"));
        Step(0.1, () => m_WaitForPhase = "result");
        Step(1, () => { });
        Step(0.2, () => screenshot("result"));
    }
}
