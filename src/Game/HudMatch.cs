using System;
using System.Linq;
using Godot;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Score, time and living players at the top.</summary>
public sealed partial class HudMatch : HudPart
{
    private const float PartWidth = 480;
    private const float PartHeight = 84;
    // Without the line of the names, for menus that begin right below.
    private const float LowHeight = 54;
    private const float Middle = PartWidth / 2;
    private const int MostLights = 8;
    private const float LightWidth = 9;
    private const float LightGap = 3;
    private const float LightsFrom = 82;
    private const int HurrySeconds = 10;

    private readonly Label m_First;
    private readonly Label m_Second;
    private readonly Label m_Time;
    private readonly Label m_FirstName;
    private readonly Label m_SecondName;
    private readonly Label m_Goal;
    private LivingPlayers? m_Living;
    private bool m_Teams;
    private bool m_Low;

    public HudMatch()
    {
        Place(LayoutPreset.CenterTop, new Vector2(-Middle, 28), new Vector2(PartWidth, PartHeight));
        m_First = AddText(38, 24, 5, color: Colors.White);
        m_Second = AddText(38, PartWidth - 24, 5, HorizontalAlignment.Right, Colors.White);
        m_Time = AddText(38, Middle, 9, HorizontalAlignment.Center, Colors.White);
        m_FirstName = AddText(14, 24, 58, color: HudTheme.Dim);
        m_SecondName = AddText(14, PartWidth - 24, 58, HorizontalAlignment.Right, HudTheme.Dim);
        m_Goal = AddText(18, Middle, PartHeight + 5, HorizontalAlignment.Center, outline: true);
    }

    /// <param name="low">Only the numbers. The names and the goal would be behind a menu.</param>
    public void Show(GameClient client, bool low)
    {
        m_Low = low;
        MatchState match = client.Match;
        GameModeInfo mode = client.Mode;
        m_Teams = client.Session.HasTeams;
        bool result = match.Phase == MatchPhase.Result;
        // Even a number that never changes would make players think about it.
        bool open = !mode.Secret && !result;
        if (open && client.Bracket is BracketDescription bracket)
        {
            ShowDuel(bracket, client, low);
            return;
        }

        int own = client.Roster.FirstOrDefault(entry => entry.PlayerId == client.Session.PlayerId).Kills;
        int best = client.Roster.Select(entry => (int)entry.Kills).DefaultIfEmpty().Max();
        string time = match.SecondsLeft > 0 ? $"{match.SecondsLeft / 60}:{match.SecondsLeft % 60:00}" : "-:--";
        Set(m_Time, time, match.SecondsLeft is > 0 and <= HurrySeconds && !result ? HudTheme.Low : HudTheme.Text);
        Set(m_First, open ? $"{(m_Teams ? match.BlueKills : own)}" : "", HudTheme.TeamColor(m_Teams ? (byte)1 : (byte)0));
        Set(m_Second, open ? $"{(m_Teams ? match.RedKills : best)}" : "", HudTheme.TeamColor(m_Teams ? (byte)2 : (byte)0));
        m_FirstName.Text = open ? Loca.Text(!m_Teams ? "hud.you" : mode.TeamNames.Count == 2 ? mode.TeamNames[0] : "team.blue") : "";
        m_SecondName.Text = open ? Loca.Text(!m_Teams ? "hud.best" : mode.TeamNames.Count == 2 ? mode.TeamNames[1] : "team.red") : "";
        m_Goal.Text = result ? Loca.Text("result.next", match.SecondsLeft) : open && match.Goal > 0 ? Loca.Text("game.goal", match.Goal) : "";
        m_Living = result ? null : LivingPlayers.Count(mode, client.Roster, client.GetRemotePlayers(), client.Session.PlayerId, client.Alive);
        m_FirstName.Visible = m_SecondName.Visible = m_Goal.Visible = !low;
        Redraw((m_Living, m_Teams, m_Low));
    }

    /// <summary>In a tournament only the two who fight count. In between there is nothing to show but the time.</summary>
    private void ShowDuel(BracketDescription bracket, GameClient client, bool low)
    {
        var live = HudBracket.Live(bracket, client.Roster);
        MatchState match = client.Match;
        Set(m_Time, match.SecondsLeft > 0 ? $"{match.SecondsLeft / 60}:{match.SecondsLeft % 60:00}" : "-:--", match.SecondsLeft is > 0 and <= HurrySeconds && live is not null ? HudTheme.Low : HudTheme.Text);
        Set(m_First, live is null ? "" : $"{live.Value.Duel.FirstWins}", HudTheme.TeamColor(1));
        Set(m_Second, live is null ? "" : $"{live.Value.Duel.SecondWins}", HudTheme.TeamColor(2));
        m_FirstName.Text = live?.First ?? "";
        m_SecondName.Text = live?.Second ?? "";
        m_Goal.Text = "";
        m_Living = null;
        m_FirstName.Visible = m_SecondName.Visible = m_Goal.Visible = !low;
        Redraw((m_Living, m_Teams, m_Low));
    }

    public override void _Draw()
    {
        DrawStyleBox(HudTheme.Panel(), new Rect2(Vector2.Zero, new Vector2(PartWidth, m_Low ? LowHeight : PartHeight)));
        DrawRect(new Rect2(Middle - 24, 0, 48, 3), HudTheme.Accent);
        if (m_Living is not LivingPlayers living)
        {
            return;
        }

        DrawLights(LightsFrom, 1, living.Alive.First, living.Total.First, HudTheme.TeamColor(m_Teams ? (byte)1 : (byte)0));
        if (m_Teams)
        {
            DrawLights(PartWidth - LightsFrom, -1, living.Alive.Second, living.Total.Second, HudTheme.TeamColor(2));
        }
    }

    /// <summary>One light for each player, from the outside to the middle. Large teams are written as a number.</summary>
    private void DrawLights(float start, int direction, int alive, int total, Color color)
    {
        const float top = 24;
        const float height = 15;
        if (total > MostLights)
        {
            float left = direction > 0 ? start : start - 90;
            DrawString(HudTheme.Font, new Vector2(left, top + 14), $"{alive}/{total}", direction > 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right, 90, 20, color);
            return;
        }

        for (int i = 0; i < total; i++)
        {
            float left = direction > 0 ? start + (i * (LightWidth + LightGap)) : start - (i * (LightWidth + LightGap)) - LightWidth;
            DrawRect(new Rect2(left, top, LightWidth, height), i < alive ? color : HudTheme.Empty);
        }
    }
}
