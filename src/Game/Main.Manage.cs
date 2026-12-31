using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>What the host can do while the match goes on. Everything here works at once.</summary>
public sealed partial class Main
{
    public void ShowManage() => OpenMenu(new MenuPage(
        () => Loca.Text("manage.title").ToUpper(),
        () =>
        [
            new MenuItem(Loca.Text("manage.map"), ShowMapChange),
            new MenuItem(Loca.Text("manage.mode"), ShowModeChange),
            new MenuItem(Loca.Text("manage.players"), ShowPlayers),
            new MenuItem(Loca.Text("bots.title_short"), ShowBots),
            new MenuItem(Loca.Text("host.rules"), ShowRules),
            new MenuItem(Loca.Text("rules.restart"), RestartMap),
            new MenuItem(Loca.Text("manage.say"), () => m_Menu.Edit("", GameServer.MaxSayLength, text =>
            {
                if (text.Trim().Length > 0)
                {
                    AskHost(server => server.Say(text));
                }
            })),
            new MenuItem(Loca.Text("evening.menu"), ShowEveningMenu),
            new MenuItem(Loca.Text("statistics.title"), ShowStatistics),
            new MenuItem(Loca.Text("main.mods"), () => ShowModsMenu()),
        ],
        m_Session is null ? ShowMainMenu : ShowGameMenu,
        null,
        () => Loca.Text("manage.note")));

    /// <summary>The server may have stopped a moment ago. The reason for that is shown elsewhere.</summary>
    private void AskHost(Action<GameServer> question)
    {
        try
        {
            m_Session?.Host?.Ask(server =>
            {
                question(server);
                return true;
            });
        }
        catch (ObjectDisposedException)
        {
        }
    }

    /// <summary>Changed rules usually wait for the next round, so nobody is surprised. The host may decide otherwise.</summary>
    private void ApplyNow()
    {
        m_Settings.Save();
        m_Session?.Host?.ChangeSettings(HostSettings());
        AskHost(server => server.ApplySettings());
        CloseMenu();
    }

    /// <summary>A server needs a moment for another map. The picture does not wait for that.</summary>
    private void StartMap(Action<GameServer> start)
    {
        if (m_Session?.Host is not ServerHost host)
        {
            return;
        }

        System.Threading.Tasks.Task.Run(() =>
        {
            try
            {
                host.Ask(server =>
                {
                    start(server);
                    return true;
                });
            }
            catch (ObjectDisposedException)
            {
                // It has just stopped. The reason is shown in a moment.
            }
        });
    }

    private void ChangeBots(int difference)
    {
        m_Settings.HostBots = Math.Clamp(m_Settings.HostBots + difference, 0, 64);
        if (m_Session?.Host is ServerHost host)
        {
            host.ChangeSettings(HostSettings());
            AskHost(server => server.ApplySettings());
        }
    }

    private void ShowMapChange() => OpenMenu(new MenuPage(
        () => Loca.Text("manage.map").ToUpper(),
        () => MapCards(m_Session!.Client.Mode, m_Session.Client.Map.Id, map =>
        {
            m_Settings.HostMap = map.Id;
            m_Settings.Save();
            m_Session.Host?.ChangeSettings(HostSettings());
            StartMap(server => server.StartMap(map.Id));
            CloseMenu();
        }),
        ShowManage) { Cards = true });

    /// <summary>If the new mode cannot be played on this map, the question for another one follows.</summary>
    internal void ShowModeChange() => OpenMenu(new MenuPage(
        () => Loca.Text("manage.mode").ToUpper(),
        () => ModeCards(null, m_Session!.Client.Session.ModeId, mode =>
        {
            if (mode.Id == m_Session.Client.Session.ModeId)
            {
                return;
            }

            if (mode.IsPlayableOn(m_Session.Client.Map))
            {
                ChangeMode(mode, m_Session.Client.Map);
            }
            else
            {
                ShowMapForMode(mode);
            }
        }),
        ShowManage,
        null,
        () => Loca.Text("manage.mode_note")) { Cards = true });

    private void ShowMapForMode(GameModeInfo mode) => OpenMenu(new MenuPage(
        () => Loca.Text("maps.title"),
        () => MapCards(mode, m_Settings.HostMap, map => ChangeMode(mode, map)),
        ShowModeChange,
        null,
        () => Loca.Text("manage.mode_note")) { Cards = true });

    private void ChangeMode(GameModeInfo mode, GameMap map)
    {
        m_Settings.HostMode = mode.Id;
        m_Settings.HostMap = map.Id;
        // Everybody joins again by himself, the same way as after a change of the mods.
        ChangeModsOfServer(now: true);
    }

    private void ShowPlayers() => OpenMenu(new MenuPage(
        () => Loca.Text("manage.players").ToUpper(),
        () => m_Session!.Client.Roster.OrderBy(entry => entry.IsBot).ThenBy(entry => entry.Team).ThenBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase).Select(entry =>
        {
            string name = entry.IsBot ? Loca.Text("manage.bot", entry.Name) : entry.Name;
            string team = entry.Team is 1 or 2 ? ModeText.TeamName(Mode, entry.Team) : "";
            return new MenuItem(Loca.Text("manage.player", name, team, entry.PingMilliseconds), () => ShowPlayer(entry.PlayerId, entry.Name));
        }).ToList(),
        ShowManage));

    private void ShowPlayer(ushort playerId, string name) => OpenMenu(new MenuPage(
        () => name.ToUpper(),
        () =>
        {
            RosterEntry? entry = m_Session!.Client.Roster.Where(other => other.PlayerId == playerId).Select(other => (RosterEntry?)other).FirstOrDefault();
            bool teams = Mode.ChoosesTeams;
            void Do(Action<GameServer> action)
            {
                AskHost(action);
                ShowPlayers();
            }

            // The host cannot remove himself, and bots follow the number in the settings.
            bool removable = entry is { IsBot: false } && playerId != m_Session.Client.Session.PlayerId;
            var items = new List<MenuItem>
            {
                new(Loca.Text("manage.to_blue"), teams && entry is { Team: not 1 } ? () => Do(server => server.MoveToTeam(playerId, 1)) : null),
                new(Loca.Text("manage.to_red"), teams && entry is { Team: not 2 } ? () => Do(server => server.MoveToTeam(playerId, 2)) : null),
                new(Loca.Text("manage.kick"), removable ? () => Do(server => server.Kick(playerId)) : null),
            };
            return items;
        },
        ShowPlayers));
}
