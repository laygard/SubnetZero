using System.Linq;
using Godot;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Presses the real keys: tricks with the weapon, then everything a host can change while the match goes on.</summary>
public sealed partial class AutoTest
{
    private const string OtherMode = "base:deathmatch";
    private const string OtherMap = "base:testhall";

    private ushort m_Moved;
    private int m_ManageStep;

    private void DriveManage()
    {
        if (m_Time < m_NextModStep)
        {
            return;
        }

        m_NextModStep = m_Time + 0.8;
        GameSession? session = m_Main.Session;
        GameClient? client = session?.Client;
        bool playing = client is { Status: ClientStatus.Connected, Alive: true };
        switch (m_ManageStep)
        {
            case 0:
                m_Main.StartHosting();
                break;
            // The weapon has to be up, and its large pictures need a moment.
            case 1 when playing:
                m_NextModStep = m_Time + 3;
                break;
            case 2 when playing:
                Screenshot("hands");
                break;
            case 3 when playing && Trick(session!):
                Screenshot("trick-1");
                m_NextModStep = m_Time + 3;
                break;
            case 4 when playing && Trick(session!):
                Screenshot("trick-2");
                m_NextModStep = m_Time + 1.5;
                break;
            case 5 when client is { Status: ClientStatus.Connected }:
                Press(Key.F8);
                break;
            case 6:
                if (!m_Main.Menu.ShownText.Contains(Loca.Text("manage.title").ToUpper()))
                {
                    Finish(false, $"F8 does not open the menu: {m_Main.Menu.ShownText}");
                    return;
                }

                Screenshot("menu");
                break;
            case 7 when SelectLine(Loca.Text("manage.players")):
                break;
            case 8:
                Screenshot("players");
                RosterEntry bot = client!.Roster.First(entry => entry is { IsBot: true, Team: 1 });
                m_Moved = bot.PlayerId;
                if (!SelectLine(bot.Name))
                {
                    return;
                }

                break;
            case 9 when SelectLine(Loca.Text("manage.to_red")):
                break;
            case 10 when client!.Roster.Any(entry => entry.PlayerId == m_Moved && entry.Team == 2):
                m_Main.ShowManage();
                break;
            case 11 when SelectLine(Loca.Text("manage.map")):
                break;
            case 12 when SelectLine(Loca.Text(client!.Content.Maps[OtherMap].NameKey)):
                break;
            case 13 when playing && client!.Map.Id == OtherMap:
                Screenshot("map");
                m_Main.ShowManage();
                break;
            case 14 when SelectLine(Loca.Text("manage.mode")):
                break;
            case 15 when SelectLine(Loca.Text(client!.Content.Modes[OtherMode].NameKey)):
                break;
            case 16 when playing && client!.Session.ModeId == OtherMode:
                Finish(true, "tricks, menu of the host, another team for a bot, another map and another mode in the running game");
                break;
            default:
                return;
        }

        m_ManageStep++;
    }

    private static bool Trick(GameSession session)
    {
        if (session.IsPlayingWithWeapon)
        {
            return true;
        }

        Press(Key.F);
        return false;
    }

    private static void Press(Key key)
    {
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = true });
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = false });
    }
}
