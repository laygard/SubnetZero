using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>The awards of the evening: funny titles that turn up one after the other, next to them the table of all matches.</summary>
public sealed partial class HudEvening : Control
{
    private const int Columns = 3;
    private const float CardWidth = 334;
    private const float CardHeight = 142;
    private const float Gap = 14;
    private const float Border = 36;
    private const float HeadHeight = 116;
    private const float FootHeight = 62;
    private const float TableWidth = 540;
    private const float RowHeight = 38;
    private const float CardsWidth = (Columns * (CardWidth + Gap)) - Gap;
    private const float PanelWidth = CardsWidth + TableWidth + (Border * 3);

    /// <summary>Of the screen, so that it does not touch its edges.</summary>
    private const float MostShare = 0.96f;
    private const float FirstCardSeconds = 0.8f;
    private const float SecondsPerCard = 1.1f;

    /// <summary>The champion lets everybody wait a little longer.</summary>
    private const float ExtraSeconds = 0.9f;
    private const float JumpSeconds = 0.22f;
    private static readonly Color m_Gold = Color.FromHtml("ffc83d");

    /// <summary>Written out, so that a missing text is noticed.</summary>
    private static readonly Dictionary<AwardKind, (string Title, string Reason)> m_Texts = new()
    {
        [AwardKind.SelfHits] = ("award.self_hits", "award.self_hits_reason"),
        [AwardKind.Falls] = ("award.falls", "award.falls_reason"),
        [AwardKind.Drownings] = ("award.drownings", "award.drownings_reason"),
        [AwardKind.TeamHits] = ("award.team_hits", "award.team_hits_reason"),
        [AwardKind.Deaths] = ("award.deaths", "award.deaths_reason"),
        [AwardKind.KilledByBots] = ("award.killed_by_bots", "award.killed_by_bots_reason"),
        [AwardKind.Wasted] = ("award.wasted", "award.wasted_reason"),
        [AwardKind.Still] = ("award.still", "award.still_reason"),
        [AwardKind.Runner] = ("award.runner", "award.runner_reason"),
        [AwardKind.Broken] = ("award.broken", "award.broken_reason"),
        [AwardKind.FavouriteVictim] = ("award.victim", "award.victim_reason"),
        [AwardKind.Melee] = ("award.melee", "award.melee_reason"),
        [AwardKind.Grenades] = ("award.grenades", "award.grenades_reason"),
        [AwardKind.Accuracy] = ("award.accuracy", "award.accuracy_reason"),
        [AwardKind.FarthestKill] = ("award.farthest", "award.farthest_reason"),
        [AwardKind.Streak] = ("award.streak", "award.streak_reason"),
        [AwardKind.Headshots] = ("award.headshots", "award.headshots_reason"),
        [AwardKind.Kills] = ("award.kills", "award.kills_reason"),
        [AwardKind.Present] = ("award.present", "award.present_reason"),
        [AwardKind.Champion] = ("award.champion", "award.champion_reason"),
    };

    private EveningSummary? m_Summary;
    private double m_Left;
    private double m_Age;
    private int m_Revealed;
    private bool m_AfterMatch;
    private int m_NextMatch;
    private string m_Foot = "";

    public HudEvening()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    /// <summary>Another title has turned up. True for the last one.</summary>
    public event Action<bool>? Revealed;

    /// <summary>It is there, even if a menu or a replay covers it at the moment.</summary>
    public bool IsOpen => m_Summary is not null;

    public int AwardsShown => m_Revealed;

    public void Open(EveningSummary summary, float seconds)
    {
        (m_Summary, m_Left, m_Age, m_Revealed, m_AfterMatch) = (summary, seconds, 0, 0, false);
        QueueRedraw();
    }

    public void Close()
    {
        m_Summary = null;
        Visible = false;
    }

    /// <param name="free">Nothing else needs the screen, no menu and no replay.</param>
    public void Follow(MatchState match, bool free)
    {
        bool result = match.Phase == MatchPhase.Result;
        if (IsOpen && m_AfterMatch && !result)
        {
            // The next match has begun.
            Close();
        }

        m_AfterMatch |= IsOpen && result;
        m_NextMatch = result ? match.SecondsLeft : 0;
        Visible = IsOpen && free;
    }

    public override void _Process(double delta)
    {
        if (!Visible || m_Summary is not EveningSummary summary)
        {
            return;
        }

        m_Left -= delta;
        if (m_Left <= 0)
        {
            Close();
            return;
        }

        m_Age += delta;
        int count = summary.Awards.Count;
        int revealed = Enumerable.Range(0, count).Count(i => m_Age >= StartOf(i, count));
        if (revealed > m_Revealed)
        {
            m_Revealed = revealed;
            Revealed?.Invoke(revealed == count);
        }

        string foot = m_NextMatch > 0 ? Loca.Text("evening.close_next", m_NextMatch) : Loca.Text("evening.close");
        if (foot != m_Foot || m_Age < StartOf(count - 1, count) + 1)
        {
            m_Foot = foot;
            QueueRedraw();
        }
    }

    private static double StartOf(int card, int count) => FirstCardSeconds + (card * SecondsPerCard) + (card == count - 1 && count > 1 ? ExtraSeconds : 0);

    public override void _Draw()
    {
        if (m_Summary is not EveningSummary summary)
        {
            return;
        }

        int rows = (summary.Awards.Count + Columns - 1) / Columns;
        float inner = Mathf.Max((rows * (CardHeight + Gap)) - Gap, (summary.Rows.Count + 1) * RowHeight);
        var size = new Vector2(PanelWidth, HeadHeight + inner + FootHeight);
        float scale = Mathf.Min(1, Mathf.Min(Size.X * MostShare / size.X, Size.Y * MostShare / size.Y));
        Vector2 corner = (Size - (size * scale)) / 2;
        // Whatever goes on behind it is only a dark picture.
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, 0.45f));
        DrawSetTransform(corner, 0, Vector2.One * scale);
        DrawStyleBox(HudTheme.Panel(m_Gold, 0.95f), new Rect2(Vector2.Zero, size));
        Write(Loca.Text("evening.title").ToUpper(), new Vector2(Border, 58), 44, m_Gold, CardsWidth);
        Write(Loca.Text("evening.numbers", summary.Matches, summary.Rows.Count, summary.Minutes / 60, $"{summary.Minutes % 60:00}"), new Vector2(Border, 92), 21, HudTheme.Dim, CardsWidth);
        DrawTable(summary.Rows, new Vector2(Border + CardsWidth + Border, HeadHeight));
        Write(m_Foot, new Vector2(Border, size.Y - 24), 20, HudTheme.Dim, size.X - (Border * 2));

        int count = summary.Awards.Count;
        for (int i = 0; i < count; i++)
        {
            var place = new Vector2(Border + (i % Columns * (CardWidth + Gap)), HeadHeight + (i / Columns * (CardHeight + Gap)));
            float age = (float)(m_Age - StartOf(i, count));
            if (age < 0)
            {
                DrawRect(new Rect2(place, new Vector2(CardWidth, CardHeight)), new Color(1, 1, 1, 0.03f));
                continue;
            }

            float grown = scale * Mathf.Lerp(1.25f, 1, Mathf.SmoothStep(0, JumpSeconds, age));
            var half = new Vector2(CardWidth / 2, CardHeight / 2);
            DrawSetTransform(corner + ((place + half) * scale) - (half * grown), 0, Vector2.One * grown);
            DrawCard(summary.Awards[i]);
            DrawSetTransform(corner, 0, Vector2.One * scale);
        }

        DrawSetTransform(Vector2.Zero);
    }

    private void DrawCard(EveningAward award)
    {
        const float left = 20;
        const float room = CardWidth - (left * 2);
        bool champion = award.Kind == AwardKind.Champion;
        Color color = champion ? m_Gold : HudTheme.Accent;
        DrawRect(new Rect2(0, 0, CardWidth, CardHeight), champion ? m_Gold with { A = 0.2f } : new Color(1, 1, 1, 0.07f));
        DrawRect(new Rect2(0, 0, 4, CardHeight), color);
        (string title, string reason) = m_Texts[award.Kind];
        Write(Loca.Text(title), new Vector2(left, 34), 22, color, room);
        Write(award.Name, new Vector2(left, 76), 32, HudTheme.Text, room);
        // Large numbers need their dots, and the name of the other one stands in some of them.
        DrawMultilineString(HudTheme.Font, new Vector2(left, 106), Loca.Text(reason, Loca.Number(award.Value), award.Other), HorizontalAlignment.Left, room, 18, maxLines: 2, modulate: HudTheme.Dim);
    }

    private void DrawTable(IReadOnlyList<EveningRow> rows, Vector2 corner)
    {
        // Right borders of the columns with numbers.
        float[] ends = [306, 396, 462, TableWidth];
        void Line(int number, string name, string[] values, int size, Color color, Color best)
        {
            float bottom = corner.Y + (number * RowHeight) + 26;
            Write(name, new Vector2(corner.X + 10, bottom), size, best, 238);
            for (int i = 0; i < ends.Length; i++)
            {
                float width = HudTheme.Font.GetStringSize(values[i], HorizontalAlignment.Left, -1, size).X;
                DrawString(HudTheme.Font, new Vector2(corner.X + ends[i] - width - (i == ends.Length - 1 ? 10 : 0), bottom), values[i], HorizontalAlignment.Left, -1, size, color);
            }
        }

        Line(0, Loca.Text("evening.name"), [Loca.Text("evening.wins"), Loca.Text("evening.matches"), Loca.Text("evening.kills"), Loca.Text("evening.deaths")], 17, HudTheme.Dim, HudTheme.Dim);
        for (int i = 0; i < rows.Count; i++)
        {
            EveningRow row = rows[i];
            if (i % 2 == 0)
            {
                DrawRect(new Rect2(corner.X, corner.Y + ((i + 1) * RowHeight), TableWidth, RowHeight), new Color(1, 1, 1, 0.05f));
            }

            Line(i + 1, $"{i + 1}. {row.Name}", [$"{row.Wins}", $"{row.Matches}", $"{row.Kills}", $"{row.Deaths}"], 21, HudTheme.Text, i == 0 && m_Revealed == m_Summary!.Awards.Count ? m_Gold : HudTheme.Text);
        }
    }

    /// <summary>Texts that are too long get smaller letters instead of losing their end.</summary>
    private void Write(string text, Vector2 at, int size, Color color, float room)
    {
        float width = HudTheme.Font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        int fitting = width <= room ? size : Math.Max(10, (int)(size * room / width));
        DrawString(HudTheme.Font, at, text, HorizontalAlignment.Left, room + 4, fitting, color);
    }
}
