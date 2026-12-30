using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Game;

/// <summary>Kills in a row: bots die by the hand of the player, one after the other. Says what was called out and when.</summary>
internal sealed partial class Tour
{
    private void PlanStreaks(Action<string> screenshot)
    {
        const int Kills = 6;
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        void Stop(float taken) => Ask(players => players.ToList().ForEach(player =>
        {
            player.Frozen = true;
            player.SetEffect("tour", new EffectDescription(600, EffectValues.None) { Taken = player.Id == main.Session!.Client.Session.PlayerId ? 0 : taken });
        }));

        void Show(StreakCall call, string name)
        {
            Step(0, () => m_WaitUntil = () => m_Called.Contains(call));
            Step(0, () => screenshot(name));
        }

        Step(0.1, () => m_Slot = 0);
        Step(0, () => m_WaitUntil = () => main.Session!.Client.Alive);
        Step(0, () =>
        {
            main.Session!.Announcer.Called += call =>
            {
                m_Called.Add(call);
                Godot.GD.Print($"streak {call} at {Godot.Time.GetTicksMsec() / 1000.0:0.00} s");
            };
            // Again and again, because whoever comes back begins without it. Nobody else may kill or die meanwhile.
            m_Always = () => Stop(0);
        });
        Step(0, () => m_WaitUntil = () => main.Session!.Client.GetRemotePlayers().Count(player => player.Alive) >= Kills);
        Step(0.5, () =>
        {
            m_Always = null;
            Stop(1);
        });
        for (int i = 0; i < Kills; i++)
        {
            // Quickly, because without a graphics card a second may pass between two pictures.
            Step(0.3, () =>
            {
                ushort self = main.Session!.Client.Session.PlayerId;
                Ask(players => players.First(player => player.Id != self && player.Alive).Hurt(1000, players.First(player => player.Id == self)));
            });
            if (i == 1)
            {
                Show(StreakCall.DoubleKill, "double");
            }
            else if (i == 4)
            {
                Show(StreakCall.MonsterKill, "monster");
                Show(StreakCall.KillingSpree, "spree");
            }
        }

        Step(1, () => { });
        Step(0.1, () => main.ShowOptions());
        Step(0.5, () => screenshot("options"));
        Step(0.5, () =>
        {
            // Those in between may be skipped, the next kill is faster than the voice.
            if (new[] { StreakCall.DoubleKill, StreakCall.MonsterKill, StreakCall.KillingSpree }.Except(m_Called).Any() || m_Called.Contains(StreakCall.Rampage))
            {
                Godot.GD.PushError($"wrong calls: {string.Join(", ", m_Called)}");
            }
        });
    }

    private readonly List<StreakCall> m_Called = [];
}
