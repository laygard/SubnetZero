using System;
using System.Linq;
using SubnetZero.ModApi;

namespace SubnetZero.Game;

/// <summary>The rule "watcher": first the player dies and chooses what happens to whom, then a bot does it to the player.</summary>
internal sealed partial class Tour
{
    private void PlanWatcher(Action<string> screenshot)
    {
        const string key = "base:watcher";
        bool saves = Godot.RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        void Until(Func<bool> condition) => Step(0, () => m_WaitUntil = condition);
        void Picture(string name)
        {
            // Without a graphics card every picture takes long, so only those that are saved are drawn. They are saved a tenth of a second later.
            Step(0.5, () => { });
            Step(0.05, () => screenshot(name));
            Step(0.12, () => Godot.RenderingServer.RenderLoopEnabled = true);
            Step(0.02, () => Godot.RenderingServer.RenderLoopEnabled = !saves);
            Step(0.3, () => { });
        }

        void OnServer(Action<IScriptPlayer, IScriptPlayer[]> action)
        {
            ushort self = main.Session!.Client.Session.PlayerId;
            main.Session.Host!.Ask(server =>
            {
                IScriptPlayer[] players = [.. ((IScriptWorld)server).Players];
                Array.ForEach(players, player => player.Frozen = true);
                action(players.First(player => player.Id == self), players);
                return true;
            });
        }

        Step(0.1, () => Godot.RenderingServer.RenderLoopEnabled = !saves);
        // Nobody may fight, a second death would spoil the plan.
        Until(() =>
        {
            OnServer((_, _) => { });
            return main.Session!.Client.Alive && main.Session.Client.GetRemotePlayers().Count(player => player.Alive) >= 3;
        });
        Step(1, () => OnServer((self, _) => self.Hurt(100000, null)));
        Until(() => !main.Session!.Client.Alive);
        // Until the first one is possible.
        Step(5, () => { });
        Picture("ready");
        Step(0.5, () => main.Session!.HoldAction(key, true));
        Step(0, () => main.Session!.HoldAction(key, false));
        Until(() => main.Menu.IsOpen);
        Picture("whom");
        Step(0.5, () => main.Menu.Select(2));
        Until(() => main.Menu.IsOpen);
        Picture("what");
        Step(1, () => main.Menu.Select(1));
        Picture("shrunk");

        // The other way round: of the two opponents of the bot only the player is left.
        Step(1, () => OnServer((self, _) => self.Respawn()));
        Until(() => main.Session!.Client.Alive);
        Step(0.5, () => OnServer((self, players) =>
        {
            players.First(player => player.Team != self.Team).Hurt(100000, null);
            foreach (IScriptPlayer friend in players.Where(player => player.Team == self.Team && player != self))
            {
                friend.Hurt(100000, null);
            }
        }));
        Until(() => main.Session!.Client.Effects.Any(running => running.Effect.Id == key));
        Picture("victim");
        Step(0.1, () => Godot.RenderingServer.RenderLoopEnabled = true);
    }
}
