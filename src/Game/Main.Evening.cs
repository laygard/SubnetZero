using System;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>The host decides when the evening is over and everybody sees the awards.</summary>
public sealed partial class Main
{
    private const string EveningFile = "user://evening.json";

    /// <summary>Not in tests: what they play or invent must never get into the numbers of real people.</summary>
    private bool m_KeepsEvening = true;

    /// <summary>What the page shows. Asked once and not for every picture.</summary>
    private EveningSummary? m_Evening;
    private bool m_EveningAfterMatch;

    public void ShowEveningMenu()
    {
        ReadEvening();
        OpenMenu(new MenuPage(
            () => Loca.Text("evening.menu").ToUpper(),
            () =>
            [
                new MenuItem(Loca.Text("evening.show_now"), HasEvening ? () => Tell(server => server.ShowEvening(afterMatch: false)) : null),
                new MenuItem(Loca.Text("evening.show_after"), ToggleEveningAfterMatch) { Control = new MenuControl(ControlKind.Toggle, OnOff(m_EveningAfterMatch)) { On = m_EveningAfterMatch } },
                new MenuItem(Loca.Text("evening.look"), HasEvening ? LookAtEvening : null),
                new MenuItem(Loca.Text("evening.new"), HasEvening ? AskForNewEvening : null),
            ],
            ShowManage,
            null,
            () => HasEvening ? $"{Loca.Text("evening.counted", m_Evening!.Matches, m_Evening.Rows.Count)}\n\n{Loca.Text("evening.note")}" : Loca.Text("evening.empty")));
    }

    private bool HasEvening => m_Evening is { Rows.Count: > 0 };

    private void ReadEvening() => AskHost(server => (m_Evening, m_EveningAfterMatch) = (server.SummarizeEvening(), server.ShowsEveningAfterMatch));

    private void Tell(Action<GameServer> action)
    {
        AskHost(action);
        CloseMenu();
    }

    private void ToggleEveningAfterMatch() => AskHost(server =>
    {
        if (server.ShowsEveningAfterMatch)
        {
            server.CancelEvening();
        }
        else
        {
            server.ShowEvening(afterMatch: true);
        }

        m_EveningAfterMatch = server.ShowsEveningAfterMatch;
    });

    private void LookAtEvening()
    {
        CloseMenu();
        m_Session!.ShowEvening(m_Evening!, m_Session.Host!.Settings.EveningSeconds);
    }

    private void AskForNewEvening() => OpenMenu(new MenuPage(
        () => Loca.Text("evening.new").ToUpper(),
        () =>
        [
            new MenuItem(Loca.Text("evening.new_yes"), () =>
            {
                AskHost(server => server.Evening.Reset());
                ShowEveningMenu();
            }),
        ],
        ShowEveningMenu,
        null,
        () => Loca.Text("evening.new_note")));
}
