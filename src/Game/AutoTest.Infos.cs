using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>"infos": several servers with different rules on this computer. Looks at each one in the list and at one while its map loads.</summary>
public sealed partial class AutoTest
{
    private readonly List<ServerHost> m_InfoHosts = [];
    private List<(Action Do, Func<bool> Is, string Name)>? m_InfoSteps;
    private int m_InfoStep;

    private static readonly GameSettings[] m_InfoMatches =
    [
        new()
        {
            ServerName = "Feierabend", ModeId = "base:capture_the_flag", MapId = "base:borgo", Bots = 8, PowerUps = 6, Traps = 4, MapRotation = ["base:borgo", "base:wadi", "base:switch"],
            Rules = new Dictionary<string, double> { ["flag_captures"] = 5, ["speed"] = 120, ["gravity"] = 60, ["headshot_only"] = 1, ["reload_time"] = 70, ["explosion_radius"] = 150, ["time_of_day"] = TimeOfDay.Night },
        },
        new() { ServerName = "Nur Taktik", ModeId = "base:tactical", MapId = "base:wadi", Password = "geheim", Bots = 10, BotsFillUp = false, BotSkill = 2, Rules = new Dictionary<string, double> { ["start_money"] = 5000 } },
        new()
        {
            // More rules than anyone changes, so that the longest list is seen.
            ServerName = "Alles anders", ModeId = "base:capture_the_flag", MapId = "base:borgo", Bots = 8, PowerUps = 6, Traps = 4, MapRotation = ["base:borgo", "base:wadi", "base:switch"],
            Rules = new Dictionary<string, double>
            {
                ["flag_captures"] = 5, ["speed"] = 120, ["gravity"] = 60, ["jump"] = 150, ["headshot_only"] = 1, ["time_of_day"] = TimeOfDay.Night, ["max_health"] = 250, ["respawn_time"] = 9,
                ["spawn_protection"] = 7, ["friendly_fire"] = 1, ["balance_teams"] = 0, ["tactical_reload"] = 1, ["reload_time"] = 70, ["explosion_radius"] = 150, ["fall_damage"] = 3, ["breakable_walls"] = 0, ["power_up_time"] = 25, ["funny_hits"] = 1,
                ["animals"] = 0, ["water_speed"] = 200, ["air_time"] = 30, ["kill_cam"] = 2, ["kill_cam_time"] = 6,
            },
        },
        new() { ServerName = "Zombies", ModeId = "base:infection", MapId = "base:testhall", Bots = 5 },
        new() { ServerName = "Standard", ModeId = "base:deathmatch", MapId = "base:pegelturm" },
    ];

    private List<(Action Do, Func<bool> Is, string Name)> PlanInfos()
    {
        string pane() => m_Main.Menu.PreviewText;
        string screen() => m_Main.Connecting.ShownText;
        // A text of the base mod, not of the game itself.
        static string Setting(string name) => $"setting.{name}";
        string Changed(string key, string value) => $"{Loca.Text(key)}, Value = {value}, Changed = True";
        string Shown(string key, string value) => $"{Loca.Text(key)}: {value}";
        void Mark(string name) => m_Main.Menu.Mark(1 + Array.FindIndex(m_Main.Menu.ShownText.Split('\n').Where(line => line.Length > 0 && char.IsAsciiDigit(line[0])).ToArray(), line => line.Contains(name)));
        return
        [
            (() => m_InfoHosts.AddRange(m_InfoMatches.Select(settings => ServerHost.Start(settings, m_Main.Content, 0))), () => true, "servers"),
            (m_Main.ShowFindMenu, () => m_InfoMatches.All(match => m_Main.Menu.ShownText.Contains(match.ServerName)), "list"),
            (() => Mark("Standard"), () => pane().Contains(Loca.Text($"{m_Main.Content.Maps["base:pegelturm"].NameKey}.description")) && !pane().Contains("Changed = True"), "list-standard"),
            (() => Mark("Nur Taktik"), () => pane().Contains(Changed(Setting("start_money"), "5000")), "list-tactical"),
            (() => Mark("Feierabend"), () => pane().Contains(Changed("rules.power_ups", "6")) && pane().Contains(Changed(Setting("flag_captures"), "5")), "list-flag"),
            (() => Mark("Alles anders"), () => pane().Contains(Changed("rules.power_ups", "6")) && pane().Contains("Changed = True") && pane().Contains("Alles anders"), "list-many"),
            // The password is asked for before anything is sent. What waits there can be seen already.
            (() => SelectLine("Nur Taktik"), () => m_Main.Connecting.HasProblem && m_Main.Connecting.ShownRules.Any(rule => rule.Name == Loca.Text(Setting("start_money"))), "password"),
            (() => Press(Godot.Key.Escape), () => m_Main.Menu.IsOpen, "back"),
            (m_Main.ShowFindMenu, () => m_Main.Menu.ShownText.Contains("Feierabend"), "list-again"),
            (() => SelectLine("Feierabend"), () => m_Main.Session?.Client.KnownSession is not null && screen().Contains(Shown("rules.power_ups", "6")) && screen().Contains(Shown("rules.speed", "120")) && screen().Contains(Shown("rules.reload_time", "70")) && screen().Contains(Shown("rules.explosion_radius", "150")), "loading"),
            // Stays there until the player has read it. The server does not let anybody shoot at them so long.
            (() => { }, () => screen().Contains($"[{Loca.Text("connect.ok")}]") && m_Main.Session?.WaitsForPlayer == true, "rules"),
            (() => m_NextModStep = m_Time + 3, () => screen().Contains($"[{Loca.Text("connect.ok")}]") && m_Main.Session!.Client.Life == 0, "rules-stay"),
            (() => Press(Godot.Key.Enter), () => screen().Contains($"[{Loca.Text("connect.attackers")}]"), "team"),
            (() => m_Main.Connecting.Answer(0), () => m_Main.IsPlaying && m_Main.Session!.Client.Team == m_Main.Session.Client.AttackingTeam, "team-chosen"),
            (m_Main.CloseGame, () => m_Main.Menu.IsOpen, "left"),
            (m_Main.ShowFindMenu, () => m_Main.Menu.ShownText.Contains("Standard"), "list-solo"),
            (() => SelectLine("Standard"), () => screen().Contains($"[{Loca.Text("connect.ok")}]"), "rules-solo"),
            // Without teams there is nothing to choose.
            (() => m_Main.Connecting.Answer(0), () => m_Main.IsPlaying, "playing-solo"),
            (m_Main.CloseGame, () => m_Main.Menu.IsOpen, "left-solo"),
            (m_Main.ShowFindMenu, () => m_Main.Menu.ShownText.Contains("Zombies"), "list-zombies"),
            (() => SelectLine("Zombies"), () => screen().Contains($"[{Loca.Text("connect.ok")}]"), "rules-zombies"),
            // It has two teams, but the mode itself says who is in which.
            (() => m_Main.Connecting.Answer(0), () => m_Main.IsPlaying && m_Main.Session!.Client.Team > 0, "playing-zombies"),
        ];
    }

    private void DriveInfos()
    {
        if (m_Time < m_NextModStep)
        {
            return;
        }

        m_NextModStep = m_Time + 1.5;
        m_InfoSteps ??= PlanInfos();
        if (m_InfoStep == m_InfoSteps.Count * 2)
        {
            EndInfos(true, "rules of every server in the list, before the password and while the map loads, OK and the choice of a team");
            return;
        }

        (Action act, Func<bool> check, string name) = m_InfoSteps[m_InfoStep / 2];
        if (m_InfoStep % 2 == 0)
        {
            m_InfoStep++;
            m_PhaseStart = m_Time;
            act();
            return;
        }

        if (!check())
        {
            // The search and the connection take a moment.
            m_NextModStep = m_Time + 0.2;
            if (m_Time > m_PhaseStart + 40)
            {
                EndInfos(false, $"{name}: {m_Main.Menu.ShownText}\n{m_Main.Menu.PreviewText}\n{m_Main.Connecting.ShownText}");
            }

            return;
        }

        if (!m_Main.Connecting.AnswersFit)
        {
            EndInfos(false, $"{name}: the buttons cover the tip");
            return;
        }

        if (!m_Main.Menu.PreviewFits)
        {
            EndInfos(false, $"{name}: the pane next to the list leaves the screen");
            return;
        }

        Screenshot(name);
        m_InfoStep++;
    }

    private void EndInfos(bool passed, string text)
    {
        m_InfoHosts.ForEach(host => host.Dispose());
        m_InfoHosts.Clear();
        Finish(passed, text);
    }
}
