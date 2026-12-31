using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>The tree of a tournament: the first round on both sides, the final in the middle.</summary>
public sealed partial class HudBracket : HudPart
{
    private const float SideMargin = 60;
    private const float TopMargin = 130;
    private const float BottomMargin = 60;
    private const float HeadHeight = 150;
    private const float FootHeight = 30;
    private const float Inside = 30;
    private const float WidestCard = 380;
    private const float HighestCard = 100;
    private const float HighestRow = 150;
    private const float FewestRows = 2;
    private const float FinalScale = 1.25f;

    /// <summary>Share of the room of one duel, the rest are gaps for the lines.</summary>
    private const float CardWidth = 0.84f;
    private const float CardHeight = 0.8f;
    private const float WinsWidth = 30;

    private IReadOnlyList<Entry> m_Players = [];
    private BracketDescription? m_Bracket;

    public HudBracket() => SetAnchorsPreset(LayoutPreset.FullRect);

    public void Show(BracketDescription bracket, IReadOnlyList<RosterEntry> roster, ushort self)
    {
        // Whoever is still here has the full name in the list of players.
        Entry[] players = [.. bracket.Players.Select(player => new Entry(
            player.Id != 0 && roster.FirstOrDefault(entry => entry.PlayerId == player.Id).Name is { Length: > 0 } name ? name : player.Name, player.Id != 0 && player.Id == self, player.Id == 0))];
        m_Bracket = bracket;
        m_Players = players;
        Redraw((bracket, string.Join('\n', players), Size, HudTheme.Accent));
    }

    /// <summary>The duel that is fought at the moment, with the names of both.</summary>
    public static (BracketDuel Duel, string First, string Second)? Live(BracketDescription? bracket, IReadOnlyList<RosterEntry> roster)
    {
        if (bracket?.Duels.FirstOrDefault(duel => duel.Live) is not BracketDuel live)
        {
            return null;
        }

        string Name(byte number) => number == 0 ? "?" : bracket.Players[number - 1] is { } player && roster.FirstOrDefault(entry => player.Id != 0 && entry.PlayerId == player.Id).Name is { Length: > 0 } name
            ? name : bracket.Players[number - 1].Name;
        return (live, Name(live.First), Name(live.Second));
    }

    public override void _Draw()
    {
        if (m_Bracket is not BracketDescription bracket || bracket.Duels.Count == 0)
        {
            return;
        }

        int rounds = bracket.Duels.Max(duel => duel.Round);
        int rows = Math.Max(1, (1 << (rounds - 1)) / 2);
        // With few players it is only as high as it has to be.
        float height = Mathf.Min(Size.Y - TopMargin - BottomMargin, HeadHeight + FootHeight + (Mathf.Max(rows, FewestRows) * HighestRow));
        var panel = new Rect2(SideMargin, TopMargin, Size.X - (SideMargin * 2), height);
        DrawStyleBox(HudTheme.Panel(opacity: Mathf.Max(HudTheme.Opacity, 0.9f)), panel);
        DrawRect(new Rect2(panel.GetCenter().X - 48, panel.Position.Y, 96, 3), HudTheme.Accent);
        Write(Loca.Text("bracket.title"), new Rect2(panel.Position.X, panel.Position.Y + 16, panel.Size.X, 40), 32, HudTheme.Text, HorizontalAlignment.Center);
        Write(Headline(bracket), new Rect2(panel.Position.X + Inside, panel.Position.Y + 60, panel.Size.X - (Inside * 2), 34), 26, HudTheme.Accent, HorizontalAlignment.Center);

        int columns = (rounds * 2) - 1;
        var area = new Rect2(panel.Position.X + Inside, panel.Position.Y + HeadHeight, panel.Size.X - (Inside * 2), panel.Size.Y - HeadHeight - FootHeight);
        float column = Mathf.Min(area.Size.X / columns, WidestCard / CardWidth);
        float row = area.Size.Y / rows;
        var card = new Vector2(column * CardWidth, Mathf.Min(row * CardHeight, HighestCard));
        ILookup<byte, BracketDuel> byRound = bracket.Duels.ToLookup(duel => duel.Round);
        Vector2 middle = area.GetCenter();

        // Middle of a duel on the screen. The first half of each round stands on the left, the other half on the right.
        Vector2 PlaceOf(int round, int index)
        {
            if (round == rounds)
            {
                return middle;
            }

            int half = byRound[(byte)round].Count() / 2;
            int away = rounds - round;
            return new Vector2(middle.X + ((index < half ? -away : away) * column), area.Position.Y + (((index % half) + 0.5f) * area.Size.Y / half));
        }

        for (int round = 1; round <= rounds; round++)
        {
            BracketDuel[] duels = [.. byRound[(byte)round]];
            string title = TitleOf(round, rounds);
            foreach (int side in round == rounds ? new[] { 0 } : [-1, 1])
            {
                float x = middle.X + (side * (rounds - round) * column);
                Write(title, new Rect2(x - (column / 2), area.Position.Y - 34, column, 24), 17, HudTheme.Dim, HorizontalAlignment.Center);
            }

            for (int i = 0; i < duels.Length; i++)
            {
                Vector2 place = PlaceOf(round, i);
                Vector2 size = round == rounds ? new Vector2(Mathf.Min(card.X * FinalScale, column), Mathf.Min(card.Y * FinalScale, row)) : card;
                if (round < rounds)
                {
                    Vector2 next = PlaceOf(round + 1, i / 2);
                    Connect(place, next, size.X / 2, duels[i].Winner != 0 && !duels[i].Bye);
                }

                DrawCard(duels[i], new Rect2(place - (size / 2), size));
            }
        }
    }

    private static string TitleOf(int round, int rounds) => (rounds - round) switch
    {
        0 => Loca.Text("bracket.final"),
        1 => Loca.Text("bracket.semi"),
        2 => Loca.Text("bracket.quarter"),
        3 => Loca.Text("bracket.eighth"),
        _ => Loca.Text("bracket.round", round),
    };

    private string Headline(BracketDescription bracket)
    {
        BracketDuel final = bracket.Duels[^1];
        if (final.Winner != 0)
        {
            return Loca.Text("bracket.champion", NameOf(final.Winner == 1 ? final.First : final.Second));
        }

        return bracket.Duels.FirstOrDefault(duel => duel.Live) is BracketDuel live
            ? Loca.Text(bracket.Open ? "bracket.next" : "bracket.now", NameOf(live.First), NameOf(live.Second)) : "";
    }

    private string NameOf(byte number) => number == 0 ? "" : m_Players[number - 1].Name;

    /// <summary>From the side of one card over the middle between both columns to the next one.</summary>
    private void Connect(Vector2 from, Vector2 to, float half, bool decided)
    {
        float way = Mathf.Sign(to.X - from.X);
        float start = from.X + (way * half);
        float turn = (from.X + to.X) / 2;
        Color color = decided ? HudTheme.Accent with { A = 0.7f } : HudTheme.Empty;
        DrawPolyline([new Vector2(start, from.Y), new Vector2(turn, from.Y), new Vector2(turn, to.Y), new Vector2(to.X - (way * half), to.Y)], color, 2);
    }

    private void DrawCard(BracketDuel duel, Rect2 card)
    {
        DrawRect(card, new Color(0.11f, 0.14f, 0.16f));
        float line = card.Size.Y / 2;
        int font = Math.Clamp((int)(line * 0.56f), 8, 26);
        for (byte side = 1; side <= 2; side++)
        {
            byte number = side == 1 ? duel.First : duel.Second;
            var area = new Rect2(card.Position.X, card.Position.Y + ((side - 1) * line), card.Size.X, line);
            bool won = duel.Winner == side;
            bool lost = duel.Winner != 0 && !won;
            if (won && !duel.Bye)
            {
                DrawRect(area, HudTheme.Accent with { A = 0.2f });
            }

            Entry? entry = number == 0 ? null : m_Players[number - 1];
            Color color = entry is null || lost ? HudTheme.Dim with { A = 0.6f } : entry.Self ? HudTheme.Accent : HudTheme.Text;
            string name = entry?.Name ?? (duel.Bye && side == 2 ? Loca.Text("bracket.bye") : "");
            // Without numbers the name may use their place too.
            bool counts = !duel.Bye && (duel.Winner != 0 || duel.Live || duel.FirstWins + duel.SecondWins > 0);
            Write(name, new Rect2(area.Position.X + 10, area.Position.Y, area.Size.X - 16 - (counts ? WinsWidth : 0), line), font, color);
            if (entry?.Self == true)
            {
                DrawRect(new Rect2(area.Position.X, area.Position.Y, 4, line), HudTheme.Accent);
            }

            if (counts)
            {
                Write($"{(side == 1 ? duel.FirstWins : duel.SecondWins)}", new Rect2(area.End.X - WinsWidth, area.Position.Y, WinsWidth - 8, line), font, color, HorizontalAlignment.Right);
            }

            if (entry?.Gone == true)
            {
                float length = Mathf.Min(HudTheme.Font.GetStringSize(name, HorizontalAlignment.Left, -1, font).X, area.Size.X - 16 - (counts ? WinsWidth : 0));
                DrawLine(new Vector2(area.Position.X + 10, area.GetCenter().Y), new Vector2(area.Position.X + 10 + length, area.GetCenter().Y), color, 1.5f);
            }
        }

        DrawLine(new Vector2(card.Position.X, card.GetCenter().Y), new Vector2(card.End.X, card.GetCenter().Y), HudTheme.Empty, 1);
        DrawRect(card, duel.Live ? HudTheme.Accent : HudTheme.Empty, false, duel.Live ? 3 : 1);
    }

    /// <summary>In the middle of the height. What does not fit is cut off.</summary>
    private void Write(string text, Rect2 area, int size, Color color, HorizontalAlignment alignment = HorizontalAlignment.Left)
    {
        Font font = HudTheme.Font;
        float ascent = font.GetAscent(size);
        float below = font.GetDescent(size);
        DrawString(font, new Vector2(area.Position.X, area.GetCenter().Y + ((ascent - below) / 2)), text, alignment, area.Size.X, size, color);
    }

    /// <param name="Self">The player at this computer.</param>
    /// <param name="Gone">Has left the server.</param>
    private sealed record Entry(string Name, bool Self, bool Gone);
}
