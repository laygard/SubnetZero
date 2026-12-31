using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>The awards of an evening with invented people: ordered in the menu, shown after the match.</summary>
internal sealed partial class Tour
{
    private void PlanEvening(Action<string> screenshot)
    {
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        Step(0.1, () => m_Slot = 0);
        Step(0, () => m_WaitUntil = () => main.Session!.Client.Alive);
        Step(0.2, () => main.Session!.Host!.Ask(server =>
        {
            InventEvening(server.Evening);
            return true;
        }));
        Step(0.2, main.ShowEveningMenu);
        Step(0.5, () => screenshot("menu"));
        Step(0.2, () => main.CloseMenu());
        Step(0, () => main.Session!.Host!.Ask(server =>
        {
            server.ShowEvening(afterMatch: true);
            server.Finish(main.Session.Client.Session.PlayerId);
            return true;
        }));
        Step(0, () => m_WaitUntil = () => main.Session!.Hud.Evening.AwardsShown >= 5);
        Step(0, () => screenshot("some"));
        Step(1.5, () => m_WaitUntil = () => main.Session!.Hud.Evening.AwardsShown == EveningAwards.Most);
        Step(1.5, () => screenshot("all"));
        Step(0.5, () =>
        {
            if (!main.Session!.CloseEvening() || main.Session.Hud.Evening.IsOpen)
            {
                Godot.GD.PushError("the awards cannot be closed");
            }
        });
        Step(1, () => screenshot("result"));
    }

    private static void InventEvening(Evening evening)
    {
        string[] names = ["Domi", "Lena", "Marvin", "Tobi", "Jule", "Kaputtmacher Karl"];
        // For each of them in the order of the names.
        var deeds = new Dictionary<Deed, double[]>
        {
            [Deed.Wins] = [3, 2, 1, 0, 1, 0],
            [Deed.Kills] = [112, 96, 121, 58, 83, 41],
            [Deed.Deaths] = [74, 81, 90, 133, 79, 102],
            [Deed.Headshots] = [18, 31, 22, 6, 12, 4],
            [Deed.SelfHits] = [2, 1, 4, 11, 0, 9],
            [Deed.Falls] = [0, 1, 0, 2, 0, 5],
            [Deed.Drownings] = [0, 0, 3, 1, 0, 0],
            [Deed.TeamHits] = [1, 0, 4, 7, 2, 13],
            [Deed.Shots] = [2100, 1500, 3900, 2600, 1700, 1900],
            [Deed.ShotHits] = [610, 540, 700, 330, 480, 260],
            [Deed.MeleeKills] = [3, 1, 2, 9, 4, 0],
            [Deed.GrenadeKills] = [6, 4, 8, 3, 5, 12],
            [Deed.FarthestKill] = [48, 87, 52, 31, 66, 24],
            [Deed.LongestStreak] = [9, 7, 11, 3, 6, 4],
            [Deed.Meters] = [9100, 7400, 11800, 8300, 14200, 6900],
            [Deed.Broken] = [40, 22, 61, 35, 18, 214],
            [Deed.StillSeconds] = [600, 2900, 500, 900, 700, 1100],
            [Deed.AliveSeconds] = [6000, 6000, 6000, 6000, 6000, 6000],
        };
        for (int match = 0; match < 7; match++)
        {
            for (int i = 0; match == 0 && i < names.Length; i++)
            {
                Tally tally = evening.Of($"tour{i}", names[i]);
                foreach ((Deed deed, double[] values) in deeds)
                {
                    tally.Add(deed, values[i]);
                }

                tally.Victims[$"tour{(i + 3) % names.Length}"] = 20 + i;
            }

            evening.FinishMatch(names.Select((name, i) => ($"tour{i}", name, false)));
        }
    }
}
